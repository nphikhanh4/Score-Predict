import { useState, useEffect } from 'react'
import './App.css'

interface PredictionResult {
  semester: number;
  input: {
    preAvg: number;
    history: number;
    semesterGPAs: number[];
    avg10: number;
  };
  predictedLabel: number;
  status: string;
  probabilities: {
    Normal: number;
    Warning: number;
    Dismissal: number;
  };
  recommendationMessage: string;
  rawScores: number[];
}

function App() {
  const [formData, setFormData] = useState({
    currentSemester: '',
    preAvg: '',
    history: '',
    avg10: ''
  });
  const [semesterGPAs, setSemesterGPAs] = useState<string[]>([]);
  const [result, setResult] = useState<PredictionResult | null>(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState('');

  useEffect(() => {
    const semester = parseInt(formData.currentSemester);
    if (semester > 1) {
      setSemesterGPAs(new Array(semester - 1).fill(''));
    } else {
      setSemesterGPAs([]);
    }
  }, [formData.currentSemester]);

  const handleChange = (e: React.ChangeEvent<HTMLInputElement>) => {
    setFormData({
      ...formData,
      [e.target.name]: e.target.value
    });
  };

  const handleGPAChange = (index: number, value: string) => {
    const newGPAs = [...semesterGPAs];
    newGPAs[index] = value;
    setSemesterGPAs(newGPAs);
  };

  const validateForm = () => {
    const semester = parseInt(formData.currentSemester);
    if (!semester || semester < 1) return 'Học kỳ hiện tại phải là số dương';

    const preAvg = parseFloat(formData.preAvg);
    if (isNaN(preAvg) || preAvg <= 0 || preAvg > 10) return 'Điểm trung bình trước đó phải từ 0.1 đến 10';

    const history = parseInt(formData.history);
    if (isNaN(history) || history < 0) return 'Lịch sử phải là số không âm';

    const avg10 = parseFloat(formData.avg10);
    if (isNaN(avg10) || avg10 <= 0 || avg10 > 10) return 'Điểm trung bình lớp 10 phải từ 0.1 đến 10';

    for (let i = 0; i < semesterGPAs.length; i++) {
      const gpa = parseFloat(semesterGPAs[i]);
      if (isNaN(gpa) || gpa <= 0 || gpa > 10) return `Điểm GPA học kỳ ${i + 1} phải từ 0.1 đến 10`;
    }

    return null;
  };

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    const validationError = validateForm();
    if (validationError) {
      setError(validationError);
      return;
    }

    setLoading(true);
    setError('');
    setResult(null);

    try {
      const payload = {
        currentSemester: parseInt(formData.currentSemester),
        preAvg: parseFloat(formData.preAvg),
        history: parseInt(formData.history),
        semesterGPAs: semesterGPAs.map(s => parseFloat(s)),
        avg10: parseFloat(formData.avg10)
      };

      const response = await fetch('http://localhost:5228/api/Predict/semester', {
        method: 'POST',
        headers: {
          'Content-Type': 'application/json'
        },
        mode: 'cors',
        body: JSON.stringify(payload)
      });

      if (!response.ok) {
        const errorText = await response.text();
        throw new Error(`API request failed: ${response.status} ${response.statusText} - ${errorText}`);
      }

      const data: PredictionResult = await response.json();
      setResult(data);
    } catch (err) {
      if (err instanceof TypeError && err.message.includes('fetch')) {
        setError('Không thể kết nối đến server. Vui lòng kiểm tra backend đang chạy trên http://localhost:5228');
      } else {
        setError(err instanceof Error ? err.message : 'Đã xảy ra lỗi không xác định');
      }
    } finally {
      setLoading(false);
    }
  };

  const semester = parseInt(formData.currentSemester) || 0;

  return (
    <div className="app">
      <h1>Dự đoán điểm sinh viên</h1>
      <form onSubmit={handleSubmit} className="form">
        <div className="form-group">
          <label htmlFor="currentSemester">Học kỳ hiện tại:</label>
          <input
            type="number"
            id="currentSemester"
            name="currentSemester"
            value={formData.currentSemester}
            onChange={handleChange}
            min="1"
            required
          />
        </div>

        {semester > 1 && (
          <div className="gpa-section">
            <h3>Điểm GPA các học kỳ trước:</h3>
            <div className="gpa-grid">
              {semesterGPAs.map((gpa, index) => (
                <div key={index} className="form-group">
                  <label htmlFor={`gpa-${index}`}>Học kỳ {index + 1}:</label>
                  <input
                    type="number"
                    id={`gpa-${index}`}
                    value={gpa}
                    onChange={(e) => handleGPAChange(index, e.target.value)}
                    min="0.1"
                    max="10"
                    step="0.1"
                    required
                  />
                </div>
              ))}
            </div>
          </div>
        )}

        <div className="form-group">
          <label htmlFor="preAvg">Điểm trung bình trước đó:</label>
          <input
            type="number"
            step="0.1"
            id="preAvg"
            name="preAvg"
            value={formData.preAvg}
            onChange={handleChange}
            min="0.1"
            max="10"
            required
          />
        </div>
        <div className="form-group">
          <label htmlFor="history">Lịch sử:</label>
          <input
            type="number"
            id="history"
            name="history"
            value={formData.history}
            onChange={handleChange}
            min="0"
            required
          />
        </div>
        <div className="form-group">
          <label htmlFor="avg10">Điểm trung bình lớp 10:</label>
          <input
            type="number"
            step="0.1"
            id="avg10"
            name="avg10"
            value={formData.avg10}
            onChange={handleChange}
            min="0.1"
            max="10"
            required
          />
        </div>
        <button type="submit" disabled={loading}>
          {loading ? 'Đang dự đoán...' : 'Dự đoán'}
        </button>
      </form>

      {error && <p className="error">{error}</p>}

      {result && (
        <div className="result">
          <h2>Kết quả dự đoán</h2>
          <div className="status-card">
            <h3>Trạng thái: {result.status}</h3>
            <p>{result.recommendationMessage}</p>
          </div>
          <h3>Xác suất:</h3>
          <div className="probabilities">
            <div className="prob-item">
              <span>Normal:</span>
              <div className="bar normal" style={{width: `${result.probabilities.Normal * 100}%`}}>
                {(result.probabilities.Normal * 100).toFixed(2)}%
              </div>
            </div>
            <div className="prob-item">
              <span>Warning:</span>
              <div className="bar warning" style={{width: `${result.probabilities.Warning * 100}%`}}>
                {(result.probabilities.Warning * 100).toFixed(2)}%
              </div>
            </div>
            <div className="prob-item">
              <span>Dismissal:</span>
              <div className="bar dismissal" style={{width: `${result.probabilities.Dismissal * 100}%`}}>
                {(result.probabilities.Dismissal * 100).toFixed(2)}%
              </div>
            </div>
          </div>
          <details>
            <summary>Chi tiết thêm</summary>
            <p><strong>Học kỳ:</strong> {result.semester}</p>
            <p><strong>Predicted Label:</strong> {result.predictedLabel}</p>
            <p><strong>Raw Scores:</strong> {result.rawScores.join(', ')}</p>
          </details>
        </div>
      )}
    </div>
  )
}

export default App
