using JobMatch.Infrastructure.Applications;
using JobMatch.Infrastructure.Identity;
using JobMatch.Infrastructure.Persistence;
using JobMatch.Infrastructure.Seeding;
using JobMatch.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace JobMatch.Infrastructure.Tests;

public sealed class DemoDataSeederTests
{
    [Fact]
    public async Task SeedAsync_CanRunTwiceWithoutDuplicates()
    {
        var options = new DbContextOptionsBuilder<JobMatchDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        await using (var firstDbContext = new TestJobMatchDbContext(options))
        {
            await DemoDataSeeder.SeedAsync(firstDbContext);
        }

        await using var dbContext = new TestJobMatchDbContext(options);
        await DemoDataSeeder.SeedAsync(dbContext);

        Assert.Equal(5, await dbContext.Users.CountAsync());
        Assert.Equal(2, await dbContext.CandidateProfiles.CountAsync());
        Assert.Equal(2, await dbContext.Resumes.CountAsync());
        Assert.Equal(2, await dbContext.CreditAccounts.CountAsync());
        Assert.Equal(3, await dbContext.Companies.CountAsync());
        Assert.Equal(3, await dbContext.CompanyMembers.CountAsync());
        Assert.Equal(8, await dbContext.Vacancies.CountAsync());
        Assert.Equal(6, await dbContext.Skills.CountAsync());
        Assert.Equal(10, await dbContext.VacancySkills.CountAsync());
        Assert.Equal(6, await dbContext.Vacancies.CountAsync(
            vacancy => vacancy.Status == VacancyStatus.Published));
        Assert.Single(await dbContext.Vacancies.Where(
            vacancy => vacancy.Status == VacancyStatus.Draft).ToListAsync());
        Assert.Single(await dbContext.Vacancies.Where(
            vacancy => vacancy.Status == VacancyStatus.Closed).ToListAsync());
        Assert.Equal(3, await dbContext.Vacancies
            .Where(vacancy => vacancy.Status == VacancyStatus.Published)
            .Select(vacancy => vacancy.WorkFormat)
            .Distinct()
            .CountAsync());
        Assert.Equal(5, await dbContext.Vacancies
            .Select(vacancy => vacancy.City)
            .Distinct()
            .CountAsync());
    }

    [Fact]
    public async Task SeedAsync_ProvidesUsableCandidatesAndPreservesApplicationBalances()
    {
        var options = new DbContextOptionsBuilder<JobMatchDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        await using var dbContext = new TestJobMatchDbContext(options);
        await DemoDataSeeder.SeedAsync(dbContext);

        var candidate = await dbContext.Users.SingleAsync(user => user.Email == "candidate.demo@example.test");
        var exhausted = await dbContext.Users.SingleAsync(user => user.Email == "candidate.exhausted@example.test");
        foreach (var user in new[] { candidate, exhausted })
        {
            Assert.Equal(UserRole.Candidate, user.Role);
            Assert.NotEqual(PasswordVerificationResult.Failed, new PasswordHasher<ApplicationUser>()
                .VerifyHashedPassword(user, user.PasswordHash!, "CandidateDemo123!"));
        }

        var vacancy = await dbContext.Vacancies.FirstAsync(item => item.Status == VacancyStatus.Published);
        var service = new ApplicationService(dbContext);
        var exhaustedBefore = await service.GetMyCreditsAsync(exhausted.Id);
        Assert.Equal(5, exhaustedBefore.Value!.DailyLimit);
        Assert.Equal(0, exhaustedBefore.Value.Balance);
        var rejected = await service.CreateAsync(exhausted.Id, vacancy.Id, "exhausted-demo", null);
        Assert.Equal("credit_limit_exhausted", rejected.Error?.Code);
        Assert.Empty(await dbContext.Applications.ToListAsync());
        Assert.Empty(await dbContext.CreditTransactions.ToListAsync());

        var created = await service.CreateAsync(candidate.Id, vacancy.Id, "candidate-demo", null);
        Assert.True(created.IsCreated);
        await DemoDataSeeder.SeedAsync(dbContext);
        Assert.Equal(4, (await service.GetMyCreditsAsync(candidate.Id)).Value!.Balance);
        Assert.Equal(0, (await service.GetMyCreditsAsync(exhausted.Id)).Value!.Balance);
        Assert.Single(await dbContext.Applications.ToListAsync());
        Assert.Single(await dbContext.CreditTransactions.ToListAsync());
    }
}
