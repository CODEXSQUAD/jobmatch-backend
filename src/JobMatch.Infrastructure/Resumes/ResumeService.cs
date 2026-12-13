using JobMatch.Application.Common;
using JobMatch.Application.Resumes;
using JobMatch.Domain;
using JobMatch.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace JobMatch.Infrastructure.Resumes;

public sealed class ResumeService(JobMatchDbContext dbContext) : IResumeService
{
    public async Task<ServiceResult<ResumeDto>> GetMineAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var profile = await FindProfileAsync(userId, cancellationToken);
        return profile?.Resume is null
            ? ServiceResult<ResumeDto>.NotFound("resume_not_found", "Резюме ещё не заполнено.")
            : ServiceResult<ResumeDto>.Ok(ToDto(profile));
    }

    public async Task<ServiceResult<ResumeDto>> UpsertMineAsync(
        Guid userId,
        UpsertResumeCommand command,
        CancellationToken cancellationToken = default)
    {
        var error = Validate(command);
        if (error is not null)
        {
            return ServiceResult<ResumeDto>.Validation("validation_error", error);
        }

        var profile = await FindProfileAsync(userId, cancellationToken);
        if (profile is null)
        {
            return ServiceResult<ResumeDto>.NotFound("profile_not_found", "Профиль соискателя не найден.");
        }

        profile.FullName = command.FullName.Trim();
        profile.Phone = command.ContactPhone.Trim();
        profile.UpdatedAt = DateTimeOffset.UtcNow;

        var resume = profile.Resume;
        var isNewResume = resume is null;
        if (isNewResume)
        {
            resume = new Resume { CandidateProfile = profile, CandidateProfileId = profile.Id };
            profile.Resume = resume;
        }
        else
        {
            dbContext.WorkExperiences.RemoveRange(resume!.WorkExperiences);
            dbContext.Educations.RemoveRange(resume.Educations);
            dbContext.ResumeSkills.RemoveRange(resume.ResumeSkills);
        }

        resume.ContactEmail = command.ContactEmail.Trim();
        resume.ContactPhone = command.ContactPhone.Trim();
        resume.DesiredPosition = command.DesiredPosition.Trim();
        resume.Summary = command.Summary.Trim();
        resume.UpdatedAt = DateTimeOffset.UtcNow;
        resume.WorkExperiences = command.WorkExperience.Select(item => new WorkExperience
        {
            CompanyName = item.CompanyName.Trim(),
            Position = item.Position.Trim(),
            StartedOn = item.StartedOn,
            EndedOn = item.EndedOn,
            Description = string.IsNullOrWhiteSpace(item.Description) ? null : item.Description.Trim(),
        }).ToList();
        resume.Educations = command.Education.Select(item => new Education
        {
            Institution = item.Institution.Trim(),
            Specialty = item.Specialty.Trim(),
            Degree = string.IsNullOrWhiteSpace(item.Degree) ? null : item.Degree.Trim(),
            GraduationYear = item.GraduationYear,
        }).ToList();

        var skillNames = command.Skills
            .Select(name => name.Trim())
            .Where(name => name.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var normalizedNames = skillNames.Select(name => name.ToLower()).ToArray();
        var existingSkills = await dbContext.Skills
            .Where(skill => normalizedNames.Contains(skill.Name.ToLower()))
            .ToListAsync(cancellationToken);
        resume.ResumeSkills = skillNames.Select(name =>
        {
            var skill = existingSkills.FirstOrDefault(item =>
                string.Equals(item.Name, name, StringComparison.OrdinalIgnoreCase)) ?? new Skill { Name = name };
            return new ResumeSkill { Resume = resume, Skill = skill };
        }).ToList();

        if (isNewResume) dbContext.Resumes.Add(resume);
        dbContext.WorkExperiences.AddRange(resume.WorkExperiences);
        dbContext.Educations.AddRange(resume.Educations);
        foreach (var link in resume.ResumeSkills)
        {
            if (dbContext.Entry(link.Skill).State == EntityState.Detached)
                dbContext.Skills.Add(link.Skill);
        }
        dbContext.ResumeSkills.AddRange(resume.ResumeSkills);

        await dbContext.SaveChangesAsync(cancellationToken);
        return ServiceResult<ResumeDto>.Ok(ToDto(profile));
    }

    private async Task<CandidateProfile?> FindProfileAsync(
        Guid userId,
        CancellationToken cancellationToken) =>
        await dbContext.CandidateProfiles
            .Include(profile => profile.Resume).ThenInclude(resume => resume!.WorkExperiences)
            .Include(profile => profile.Resume).ThenInclude(resume => resume!.Educations)
            .Include(profile => profile.Resume).ThenInclude(resume => resume!.ResumeSkills).ThenInclude(link => link.Skill)
            .SingleOrDefaultAsync(profile => profile.UserId == userId, cancellationToken);

    private static string? Validate(UpsertResumeCommand input)
    {
        if (string.IsNullOrWhiteSpace(input.FullName) || input.FullName.Trim().Length > 200)
            return "Укажите имя длиной до 200 символов.";
        if (string.IsNullOrWhiteSpace(input.ContactEmail) || !input.ContactEmail.Contains('@') || input.ContactEmail.Trim().Length > 320)
            return "Укажите корректный контактный email.";
        if (string.IsNullOrWhiteSpace(input.ContactPhone) || input.ContactPhone.Trim().Length > 32)
            return "Укажите контактный телефон длиной до 32 символов.";
        if (string.IsNullOrWhiteSpace(input.DesiredPosition) || input.DesiredPosition.Trim().Length > 200)
            return "Укажите желаемую должность длиной до 200 символов.";
        if (string.IsNullOrWhiteSpace(input.Summary)) return "Добавьте описание опыта.";
        if (input.Skills.Any(skill => skill.Trim().Length > 100)) return "Название навыка не должно превышать 100 символов.";
        if (input.WorkExperience.Any(item => string.IsNullOrWhiteSpace(item.CompanyName) || string.IsNullOrWhiteSpace(item.Position)))
            return "Укажите компанию и должность для каждого места работы.";
        if (input.WorkExperience.Any(item => item.EndedOn is not null && item.EndedOn < item.StartedOn))
            return "Дата окончания работы не может быть раньше даты начала.";
        if (input.Education.Any(item => string.IsNullOrWhiteSpace(item.Institution) || string.IsNullOrWhiteSpace(item.Specialty)))
            return "Укажите учебное заведение и специальность.";
        return null;
    }

    internal static ResumeDto ToDto(CandidateProfile profile)
    {
        var resume = profile.Resume!;
        return new ResumeDto(
            profile.FullName,
            resume.ContactEmail,
            resume.ContactPhone,
            resume.DesiredPosition,
            resume.Summary,
            resume.ResumeSkills.Select(link => link.Skill.Name).Order().ToArray(),
            resume.WorkExperiences.Select(item => new WorkExperienceDto(item.CompanyName, item.Position, item.StartedOn, item.EndedOn, item.Description)).ToArray(),
            resume.Educations.Select(item => new EducationDto(item.Institution, item.Specialty, item.Degree, item.GraduationYear)).ToArray());
    }
}
