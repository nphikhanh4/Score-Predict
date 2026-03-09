namespace StudentScorePredictorApi.Models;

public class PredictionOutput
{
    public int PredictedLabel { get; set; }
    public string Status { get; set; } = string.Empty;
    public Dictionary<string, double> Probabilities { get; set; } = new();
}

/// <summary>
/// Response model for semester-based prediction with detailed message
/// </summary>
public class SemesterPredictionResponse
{
    /// <summary>
    /// Học kỳ dự đoán
    /// </summary>
    public int Semester { get; set; }

    /// <summary>
    /// Dữ liệu đầu vào
    /// </summary>
    public InputSummary Input { get; set; } = new();

    /// <summary>
    /// Nhãn dự đoán (0=Normal, 1=Warning, 2=Dismissal)
    /// </summary>
    public int PredictedLabel { get; set; }

    /// <summary>
    /// Tên tình trạng dự đoán
    /// </summary>
    public string Status { get; set; } = string.Empty;

    /// <summary>
    /// Xác suất cho từng lớp (Normal, Warning, Dismissal)
    /// </summary>
    public Dictionary<string, double> Probabilities { get; set; } = new();

    /// <summary>
    /// Thông điệp khuyến nghị dựa trên kết quả dự đoán
    /// </summary>
    public string RecommendationMessage { get; set; } = string.Empty;

    /// <summary>
    /// Raw scores trước khi softmax (for debugging)
    /// </summary>
    public double[] RawScores { get; set; } = new double[3];

    public class InputSummary
    {
        public float PreAvg { get; set; }
        public int History { get; set; }
        public float[] SemesterGPAs { get; set; } = new float[8];
        public float Avg10 { get; set; }
    }
}
