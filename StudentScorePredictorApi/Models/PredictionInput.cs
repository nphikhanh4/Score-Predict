namespace StudentScorePredictorApi.Models;

public class PredictionInput
{
    public float PreAvg { get; set; }
    public float History { get; set; }
    public float S1 { get; set; }
    public float S2 { get; set; }
    public float S3 { get; set; }
    public float S4 { get; set; }
    public float S5 { get; set; }
    public float S6 { get; set; }
    public float S7 { get; set; }
    public float S8 { get; set; }
    public float Avg10 { get; set; }
}

/// <summary>
/// Request model for semester-based prediction (Stage 2)
/// Automatically validates number of previous semesters based on current semester
/// </summary>
public class SemesterPredictionRequest
{
    /// <summary>
    /// Học kỳ hiện tại (2-10). Số kỳ trước sẽ được tính từ đây
    /// </summary>
    public int CurrentSemester { get; set; } = 6;

    /// <summary>
    /// Điểm TB môn tiên quyết (0-10)
    /// </summary>
    public float PreAvg { get; set; } = 7.0f;

    /// <summary>
    /// Số lần bị cảnh báo trước
    /// </summary>
    public int History { get; set; } = 0;

    /// <summary>
    /// GPA của các kỳ trước (S1 đến S8). Chỉ cần nhập đến kỳ thứ (CurrentSemester-1)
    /// </summary>
    public float[] SemesterGPAs { get; set; } = new float[8];

    /// <summary>
    /// Điểm quá trình kỳ hiện tại (0-10)
    /// </summary>
    public float Avg10 { get; set; } = 7.0f;
}