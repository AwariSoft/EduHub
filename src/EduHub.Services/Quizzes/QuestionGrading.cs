using EduHub.Data.Entities;

namespace EduHub.Services.Quizzes;

public interface IQuestionGrader
{
    bool Supports(QuestionType type);
    bool Grade(QuizQuestion question, string response);
}

public sealed class ChoiceGrader : IQuestionGrader
{
    public bool Supports(QuestionType type) => type is QuestionType.MultipleChoice or QuestionType.TrueFalse;
    public bool Grade(QuizQuestion question, string response) => question.Options.Any(o => o.IsCorrect && o.Text == response);
}

public sealed class FillBlankGrader : IQuestionGrader
{
    public bool Supports(QuestionType type) => type == QuestionType.FillInBlank;
    public bool Grade(QuizQuestion question, string response) => question.Options.Any(o => o.IsCorrect &&
        string.Equals(o.Text, response.Trim(), StringComparison.OrdinalIgnoreCase));
}
