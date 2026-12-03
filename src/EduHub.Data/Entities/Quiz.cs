namespace EduHub.Data.Entities;

public enum QuestionType { MultipleChoice, TrueFalse, FillInBlank }

public sealed class Quiz
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public int? SectionId { get; set; }
    public string Title { get; set; } = "";
    public int PassingScorePercent { get; set; }
    public bool IsRequired { get; set; }
    public List<QuizQuestion> Questions { get; set; } = [];
}

public sealed class QuizQuestion
{
    public int Id { get; set; }
    public int QuizId { get; set; }
    public QuestionType Type { get; set; }
    public string Text { get; set; } = "";
    public string Explanation { get; set; } = "";
    public int Points { get; set; }
    public List<QuizOption> Options { get; set; } = [];
}

public sealed class QuizOption
{
    public int Id { get; set; }
    public int QuizQuestionId { get; set; }
    public string Text { get; set; } = "";
    public bool IsCorrect { get; set; }
}

public sealed class QuizAttempt
{
    public int Id { get; set; }
    public int EnrollmentId { get; set; }
    public int QuizId { get; set; }
    public DateTime StartedAtUtc { get; set; }
    public DateTime? SubmittedAtUtc { get; set; }
    public int ScorePercent { get; set; }
    public bool Passed { get; set; }
    public List<QuizAttemptAnswer> Answers { get; set; } = [];
}

public sealed class QuizAttemptAnswer
{
    public int Id { get; set; }
    public int QuizAttemptId { get; set; }
    public int QuizQuestionId { get; set; }
    public string Response { get; set; } = "";
    public bool Correct { get; set; }
}
