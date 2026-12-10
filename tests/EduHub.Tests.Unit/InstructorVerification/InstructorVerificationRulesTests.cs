using EduHub.Data.Entities;

namespace EduHub.Tests.Unit.InstructorVerification;

public sealed class InstructorVerificationRulesTests
{
    private static readonly DateTime Now = new(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc);
    private static InstructorQualifications Qualifications(string evidence = "https://example.test/portfolio") =>
        new("Developer", new string('a', 200), "C#", 0, "Self-taught", "Projects", "None yet", "English",
            evidence, "https://example.test/demo");

    [Fact]
    public void New_draft_cannot_skip_to_review_or_submit_without_evidence()
    {
        var draft = InstructorApplication.CreateDraft(1, 1, Now);
        Assert.Throws<InvalidOperationException>(() => draft.BeginReview(Now));
        Assert.Throws<InvalidOperationException>(() => draft.Submit([], Now));
        Assert.Equal(InstructorApplicationStatus.Draft, draft.Status);
    }

    [Fact]
    public void Draft_allows_self_taught_applicant_and_requires_versioned_terms()
    {
        var draft = InstructorApplication.CreateDraft(1, 1, Now);
        draft.UpdateQualifications(Qualifications(), Now);
        Assert.Equal(0, draft.YearsOfExperience);
        Assert.Equal("Self-taught", draft.Education);
        Assert.Throws<ArgumentException>(() => draft.AcceptTerms("  ", Now));
        draft.AcceptTerms("v1", Now);
        Assert.Equal("v1", draft.TermsVersion);
        Assert.Equal(Now, draft.TermsAcceptedAtUtc);
    }

    [Theory]
    [InlineData("http://example.test/portfolio")]
    [InlineData("javascript:alert(1)")]
    [InlineData("https://user:password@example.test/")]
    public void Evidence_urls_reject_unsafe_schemes_and_embedded_credentials(string url)
    {
        var draft = InstructorApplication.CreateDraft(1, 1, Now);
        Assert.Throws<ArgumentException>(() => draft.UpdateQualifications(Qualifications(url), Now));
        Assert.Empty(draft.ProfessionalTitle); // failed validation must not partially update the draft
    }

    [Theory]
    [InlineData(20, 15, 25, 20, 10, true)]
    [InlineData(15, 10, 20, 20, 10, true)] // exactly 75
    [InlineData(15, 10, 19, 20, 10, false)]
    [InlineData(20, 15, 25, 19, 10, false)] // high total but teaching below minimum
    [InlineData(21, 15, 25, 30, 10, false)] // above per-category limit
    [InlineData(-1, 15, 25, 30, 10, false)]
    public void Evaluation_requires_valid_component_scores_and_both_thresholds(int experience, int qualifications,
        int portfolio, int teaching, int completeness, bool eligible)
    {
        Assert.Equal(eligible, new InstructorEvaluation(experience, qualifications, portfolio, teaching, completeness).MeetsApprovalThreshold);
    }
}
