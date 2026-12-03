using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PeopleHub.Data.Entities;

namespace PeopleHub.Data.Configurations;

public sealed class SurveyConfiguration : IEntityTypeConfiguration<Survey>
{
    public void Configure(EntityTypeBuilder<Survey> builder)
    {
        builder.ConfigureBase();
        builder.Property(x => x.Title).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(2000);
        builder.Property(x => x.UpdatedAt).IsRequired();
        builder.StringEnum(x => x.Status);

        builder.HasIndex(x => x.Status);
        builder.ToTable(t => t.HasCheckConstraint(
            "ck_surveys_dates", "closes_on IS NULL OR opens_on IS NULL OR closes_on >= opens_on"));
    }
}

public sealed class SurveyQuestionConfiguration : IEntityTypeConfiguration<SurveyQuestion>
{
    public void Configure(EntityTypeBuilder<SurveyQuestion> builder)
    {
        builder.ConfigureBase();
        builder.Property(x => x.Text).HasMaxLength(500).IsRequired();
        builder.StringEnum(x => x.QuestionType);

        builder.HasIndex(x => new { x.SurveyId, x.QuestionOrder }).IsUnique();

        builder.ForeignKey<SurveyQuestion, Survey>(x => x.SurveyId);
        builder.ToTable(t => t.HasCheckConstraint("ck_survey_questions_order_positive", "question_order > 0"));
    }
}

public sealed class SurveyResponseConfiguration : IEntityTypeConfiguration<SurveyResponse>
{
    public void Configure(EntityTypeBuilder<SurveyResponse> builder)
    {
        builder.ConfigureBase();
        builder.Property(x => x.UpdatedAt).IsRequired();

        builder.HasIndex(x => new { x.SurveyId, x.EmployeeId }).IsUnique();

        builder.ForeignKey<SurveyResponse, Survey>(x => x.SurveyId);
        builder.ForeignKey<SurveyResponse, Employee>(x => x.EmployeeId);
    }
}

public sealed class SurveyAnswerConfiguration : IEntityTypeConfiguration<SurveyAnswer>
{
    public void Configure(EntityTypeBuilder<SurveyAnswer> builder)
    {
        builder.ConfigureBase();
        builder.Property(x => x.TextValue).HasMaxLength(2000);

        builder.HasIndex(x => new { x.ResponseId, x.QuestionId }).IsUnique();

        builder.ForeignKey<SurveyAnswer, SurveyResponse>(x => x.ResponseId);
        builder.ForeignKey<SurveyAnswer, SurveyQuestion>(x => x.QuestionId);
        builder.ToTable(t => t.HasCheckConstraint(
            "ck_survey_answers_rating_range", "rating_value IS NULL OR (rating_value >= 0 AND rating_value <= 10)"));
    }
}
