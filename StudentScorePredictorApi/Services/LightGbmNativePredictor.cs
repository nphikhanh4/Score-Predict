using Microsoft.AspNetCore.Hosting;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using StudentScorePredictorApi.Models;

namespace StudentScorePredictorApi.Services;

public class LightGbmNativePredictor : IDisposable
{
    private LightGBMTree? _model;
    private static readonly string[] ClassNames = { "Normal", "Warning", "Dismissal" };
    private static readonly Dictionary<int, string> LabelMap = new()
    {
        { 0, "Normal (Bình thường)" },
        { 1, "Warning (Cảnh báo học tập)" },
        { 2, "Dismissal (Nguy cơ đuổi học)" }
    };

    public LightGbmNativePredictor(IWebHostEnvironment env)
    {
        string modelPath = Path.Combine(env.ContentRootPath, "model.txt");

        if (!File.Exists(modelPath))
        {
            throw new FileNotFoundException($"Không tìm thấy {modelPath}. Export từ Colab và set Copy to Output Directory = Copy if newer.");
        }

        // Load model từ text file
        _model = new LightGBMTree(modelPath);
    }

    public PredictionOutput Predict(PredictionInput input)
    {
        if (_model == null)
            throw new InvalidOperationException("Model chưa được load.");

        float[] features = new float[11]
        {
            input.PreAvg, input.History, input.S1, input.S2, input.S3,
            input.S4, input.S5, input.S6, input.S7, input.S8, input.Avg10
        };

        // Dự đoán raw scores từ tất cả cây
        double[] rawScores = _model.PredictRaw(features);

        // Áp dụng softmax để chuyển thành probabilities
        double[] probabilities = Softmax(rawScores);

        int predictedIndex = Array.IndexOf(probabilities, probabilities.Max());

        return new PredictionOutput
        {
            PredictedLabel = predictedIndex,
            Status = ClassNames[predictedIndex],
            Probabilities = new Dictionary<string, double>
            {
                { ClassNames[0], probabilities[0] },
                { ClassNames[1], probabilities[1] },
                { ClassNames[2], probabilities[2] }
            }
        };
    }

    /// <summary>
    /// Dự đoán với xác thực dựa trên học kỳ (Stage 2 - Có avg10)
    /// </summary>
    public SemesterPredictionResponse PredictWithSemester(SemesterPredictionRequest request)
    {
        if (_model == null)
            throw new InvalidOperationException("Model chưa được load.");

        // Validate semester
        if (request.CurrentSemester < 2 || request.CurrentSemester > 10)
            throw new ArgumentException("Học kỳ hiện tại phải từ 2 đến 10", nameof(request.CurrentSemester));

        // Calculate number of previous semesters (max 8)
        int numPrevSemesters = Math.Min(request.CurrentSemester - 1, 8);

        // Prepare semester GPAs - fill zeros for semesters that don't exist
        float[] semesterGPAs = new float[8];
        Array.Copy(request.SemesterGPAs, semesterGPAs, Math.Min(request.SemesterGPAs.Length, 8));
        // Zero out semesters beyond current
        for (int i = numPrevSemesters; i < 8; i++)
        {
            semesterGPAs[i] = 0f;
        }

        // Create prediction input
        var input = new PredictionInput
        {
            PreAvg = request.PreAvg,
            History = request.History,
            S1 = semesterGPAs[0],
            S2 = semesterGPAs[1],
            S3 = semesterGPAs[2],
            S4 = semesterGPAs[3],
            S5 = semesterGPAs[4],
            S6 = semesterGPAs[5],
            S7 = semesterGPAs[6],
            S8 = semesterGPAs[7],
            Avg10 = request.Avg10
        };

        // Predict
        var prediction = Predict(input);

        // Get probabilities
        var probs = new double[3];
        probs[0] = prediction.Probabilities[ClassNames[0]];
        probs[1] = prediction.Probabilities[ClassNames[1]];
        probs[2] = prediction.Probabilities[ClassNames[2]];

        // Get raw scores for debugging
        var rawScores = _model.PredictRaw(new float[11] {
            request.PreAvg, request.History, semesterGPAs[0], semesterGPAs[1], semesterGPAs[2],
            semesterGPAs[3], semesterGPAs[4], semesterGPAs[5], semesterGPAs[6], semesterGPAs[7], request.Avg10
        });

        // Generate recommendation message
        string message = prediction.PredictedLabel switch
        {
            0 => "Sinh viên đang học tập ổn định.",
            1 => "Cần can thiệp sớm: hỗ trợ học tập, nhắc nhở cải thiện điểm quá trình.",
            2 => "Nguy cơ cao: cần gặp cố vấn học tập hoặc phòng đào tạo ngay lập tức.",
            _ => "Kết quả dự đoán không xác định"
        };

        return new SemesterPredictionResponse
        {
            Semester = request.CurrentSemester,
            Input = new SemesterPredictionResponse.InputSummary
            {
                PreAvg = request.PreAvg,
                History = request.History,
                SemesterGPAs = semesterGPAs,
                Avg10 = request.Avg10
            },
            PredictedLabel = prediction.PredictedLabel,
            Status = LabelMap[prediction.PredictedLabel],
            Probabilities = new Dictionary<string, double>
            {
                { "Normal", probs[0] },
                { "Warning", probs[1] },
                { "Dismissal", probs[2] }
            },
            RawScores = rawScores,
            RecommendationMessage = message
        };
    }

    private static double[] Softmax(double[] scores)
    {
        double max = scores.Max();
        double sum = 0;
        var result = new double[scores.Length];
        for (int i = 0; i < scores.Length; i++)
        {
            result[i] = Math.Exp(scores[i] - max);
            sum += result[i];
        }
        for (int i = 0; i < result.Length; i++)
            result[i] /= sum;
        return result;
    }

    public void Dispose()
    {
        _model = null;
    }
}

/// <summary>
/// LightGBM Tree Model Parser - Parses LightGBM text model format and provides prediction
/// </summary>
internal class LightGBMTree
{
    private TreeNode[] _trees = Array.Empty<TreeNode>();
    private int _numClass;

    public LightGBMTree(string modelPath)
    {
        LoadModel(modelPath);
    }

    private void LoadModel(string modelPath)
    {
        var lines = File.ReadAllLines(modelPath);
        var treeList = new List<TreeNode>();
        var treeLinesList = new List<List<string>>();
        var currentTree = new List<string>();

        // Parse model file
        bool inTree = false;
        foreach (var line in lines)
        {
            if (line.StartsWith("num_class="))
            {
                // Parse num_class
                var match = System.Text.RegularExpressions.Regex.Match(line, @"num_class=(\d+)");
                if (match.Success)
                    _numClass = int.Parse(match.Groups[1].Value);
            }

            if (line.StartsWith("objective="))
            {
                // Also try to parse from objective line if num_class not found
                var match = System.Text.RegularExpressions.Regex.Match(line, @"num_class:(\d+)");
                if (match.Success && _numClass == 0)
                    _numClass = int.Parse(match.Groups[1].Value);
            }

            if (line.StartsWith("Tree="))
            {
                if (inTree && currentTree.Count > 0)
                {
                    treeList.Add(ParseTree(currentTree));
                    treeLinesList.Add(new List<string>(currentTree));
                    currentTree.Clear();
                }
                inTree = true;
            }
            else if (inTree)
            {
                // Only collect lines that are part of tree data
                var trimmed = line.Trim();
                if (!string.IsNullOrEmpty(trimmed))
                {
                    currentTree.Add(line);
                }
            }
        }

        if (currentTree.Count > 0)
        {
            treeList.Add(ParseTree(currentTree));
            treeLinesList.Add(new List<string>(currentTree));
        }

        _trees = treeList.ToArray();

        // Validate that we have a valid model
        if (_numClass == 0)
            throw new InvalidOperationException("Could not parse num_class from model file");

        if (_trees.Length == 0)
            throw new InvalidOperationException("No trees found in model file");
    }

    private TreeNode ParseTree(List<string> treeLines)
    {
        var root = new TreeNode();
        var nodes = new Dictionary<int, TreeNode>();
        nodes[0] = root;

        string[]? splitFeatures = null;
        string[]? thresholds = null;
        string[]? leftChildren = null;
        string[]? rightChildren = null;
        string[]? leafValues = null;
        double shrinkage = 1.0; // Default

        foreach (var line in treeLines)
        {
            var trimmedLine = line.Trim();
            if (trimmedLine.StartsWith("split_feature="))
            {
                splitFeatures = trimmedLine.Substring("split_feature=".Length).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            }
            else if (trimmedLine.StartsWith("threshold="))
            {
                thresholds = trimmedLine.Substring("threshold=".Length).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            }
            else if (trimmedLine.StartsWith("left_child="))
            {
                leftChildren = trimmedLine.Substring("left_child=".Length).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            }
            else if (trimmedLine.StartsWith("right_child="))
            {
                rightChildren = trimmedLine.Substring("right_child=".Length).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            }
            else if (trimmedLine.StartsWith("leaf_value="))
            {
                leafValues = trimmedLine.Substring("leaf_value=".Length).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            }
            else if (trimmedLine.Contains("shrinkage="))
            {
                var match = System.Text.RegularExpressions.Regex.Match(trimmedLine, @"shrinkage=(\d+(?:\.\d+)?)");
                if (match.Success)
                {
                    shrinkage = double.Parse(match.Groups[1].Value);
                }
            }
        }

        if (splitFeatures == null)
            throw new InvalidOperationException("Missing split_feature field in tree");
        if (thresholds == null)
            throw new InvalidOperationException("Missing threshold field in tree");
        if (leftChildren == null)
            throw new InvalidOperationException("Missing left_child field in tree");
        if (rightChildren == null)
            throw new InvalidOperationException("Missing right_child field in tree");
        if (leafValues == null)
            throw new InvalidOperationException("Missing leaf_value field in tree");

        // Set shrinkage for root node (will be used for the whole tree)
        root.Shrinkage = shrinkage;

        // Build the tree structure
        for (int i = 0; i < splitFeatures.Length; i++)
        {
            if (!nodes.ContainsKey(i))
                nodes[i] = new TreeNode();

            var node = nodes[i];
            node.SplitFeature = int.Parse(splitFeatures[i]);
            node.Threshold = double.Parse(thresholds[i]);

            int leftIdx = int.Parse(leftChildren[i]);
            int rightIdx = int.Parse(rightChildren[i]);

            if (leftIdx >= 0)
            {
                if (!nodes.ContainsKey(leftIdx))
                    nodes[leftIdx] = new TreeNode();
                node.LeftChild = nodes[leftIdx];
            }
            else
            {
                // Negative index means leaf node
                int leafIdx = -leftIdx - 1;
                if (leafIdx < leafValues.Length)
                {
                    var leafNode = new TreeNode { LeafValue = double.Parse(leafValues[leafIdx]) };
                    node.LeftChild = leafNode;
                }
            }

            if (rightIdx >= 0)
            {
                if (!nodes.ContainsKey(rightIdx))
                    nodes[rightIdx] = new TreeNode();
                node.RightChild = nodes[rightIdx];
            }
            else
            {
                // Negative index means leaf node
                int leafIdx = -rightIdx - 1;
                if (leafIdx < leafValues.Length)
                {
                    var leafNode = new TreeNode { LeafValue = double.Parse(leafValues[leafIdx]) };
                    node.RightChild = leafNode;
                }
            }
        }

        return root;
    }

    public double[] PredictRaw(float[] features)
    {
        var scores = new double[_numClass > 1 ? _numClass : 1];
        
        // With num_tree_per_iteration=3, trees are arranged in round-robin layout:
        // Trees 0, 3, 6, 9... for class 0
        // Trees 1, 4, 7, 10... for class 1  
        // Trees 2, 5, 8, 11... for class 2
        int treePerClass = _trees.Length / _numClass;
        
        for (int classIdx = 0; classIdx < _numClass; classIdx++)
        {
            double score = 0;
            for (int treeIdx = 0; treeIdx < treePerClass; treeIdx++)
            {
                // Round-robin: tree index = treeIdx * numClass + classIdx
                int globalTreeIdx = treeIdx * _numClass + classIdx;
                if (globalTreeIdx < _trees.Length)
                {
                    double treeScore = PredictTree(_trees[globalTreeIdx], features);
                    score += _trees[globalTreeIdx].Shrinkage * treeScore;
                }
            }
            scores[classIdx] = score;
        }

        return scores;
    }

    private double PredictTree(TreeNode node, float[] features)
    {
        if (node.LeafValue.HasValue)
            return node.LeafValue.Value;

        float featureValue = features[node.SplitFeature];
        if (featureValue < node.Threshold)
            return node.LeftChild != null ? PredictTree(node.LeftChild, features) : 0;
        else
            return node.RightChild != null ? PredictTree(node.RightChild, features) : 0;
    }
}

internal class TreeNode
{
    public int SplitFeature { get; set; }
    public double Threshold { get; set; }
    public double? LeafValue { get; set; }
    public double Shrinkage { get; set; } = 1.0; // Default shrinkage
    public TreeNode? LeftChild { get; set; }
    public TreeNode? RightChild { get; set; }
}