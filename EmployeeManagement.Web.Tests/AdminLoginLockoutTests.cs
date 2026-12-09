using EmployeeManagement.Web.Services.Authentication;

namespace EmployeeManagement.Web.Tests;

public sealed class AdminLoginLockoutTests : IDisposable
{
    private readonly string _directory =
        Path.Combine(Path.GetTempPath(), $"employee-management-lockout-tests-{Guid.NewGuid():N}");
    private readonly ManualTimeProvider _timeProvider =
        new(new DateTimeOffset(2026, 12, 9, 12, 0, 0, TimeSpan.Zero));

    private string StateFilePath => Path.Combine(_directory, "lockout.json");

    [Fact]
    public async Task FifthFailedAttemptRejectsSubsequentValidCredentials()
    {
        var lockout = CreateLockout();

        for (var attempt = 0; attempt < AdminLoginLockout.MaximumFailedAttempts; attempt++)
        {
            Assert.Equal(
                AdminLoginAttemptResult.Rejected,
                await lockout.EvaluateAsync(usernameMatches: true, credentialsAreValid: false));
        }

        Assert.Equal(
            AdminLoginAttemptResult.Rejected,
            await lockout.EvaluateAsync(usernameMatches: true, credentialsAreValid: true));
    }

    [Fact]
    public async Task LockoutSurvivesCreatingANewServiceInstance()
    {
        var firstInstance = CreateLockout();
        await RecordFiveFailuresAsync(firstInstance);

        var restartedInstance = CreateLockout();

        Assert.Equal(
            AdminLoginAttemptResult.Rejected,
            await restartedInstance.EvaluateAsync(usernameMatches: true, credentialsAreValid: true));
    }

    [Fact]
    public async Task SuccessfulLoginResetsFailedAttemptCount()
    {
        var lockout = CreateLockout();
        await RecordFailuresAsync(lockout, AdminLoginLockout.MaximumFailedAttempts - 1);

        Assert.Equal(
            AdminLoginAttemptResult.Succeeded,
            await lockout.EvaluateAsync(usernameMatches: true, credentialsAreValid: true));

        await RecordFailuresAsync(lockout, AdminLoginLockout.MaximumFailedAttempts - 1);

        Assert.Equal(
            AdminLoginAttemptResult.Succeeded,
            await lockout.EvaluateAsync(usernameMatches: true, credentialsAreValid: true));
    }

    [Fact]
    public async Task LockoutExpiresAfterFifteenMinutes()
    {
        var lockout = CreateLockout();
        await RecordFiveFailuresAsync(lockout);
        _timeProvider.Advance(AdminLoginLockout.LockoutDuration);

        Assert.Equal(
            AdminLoginAttemptResult.Succeeded,
            await lockout.EvaluateAsync(usernameMatches: true, credentialsAreValid: true));
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    private AdminLoginLockout CreateLockout()
    {
        return new AdminLoginLockout(StateFilePath, _timeProvider);
    }

    private static async Task RecordFiveFailuresAsync(AdminLoginLockout lockout)
    {
        await RecordFailuresAsync(lockout, AdminLoginLockout.MaximumFailedAttempts);
    }

    private static async Task RecordFailuresAsync(AdminLoginLockout lockout, int count)
    {
        for (var attempt = 0; attempt < count; attempt++)
        {
            Assert.Equal(
                AdminLoginAttemptResult.Rejected,
                await lockout.EvaluateAsync(usernameMatches: true, credentialsAreValid: false));
        }
    }

    private sealed class ManualTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        private DateTimeOffset _utcNow = utcNow;

        public override DateTimeOffset GetUtcNow() => _utcNow;

        public void Advance(TimeSpan duration)
        {
            _utcNow = _utcNow.Add(duration);
        }
    }
}
