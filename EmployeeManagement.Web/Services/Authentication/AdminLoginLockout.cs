using System.Text.Json;

namespace EmployeeManagement.Web.Services.Authentication;

public enum AdminLoginAttemptResult
{
    Rejected,
    Succeeded
}

public sealed class AdminLoginLockout
{
    public const int MaximumFailedAttempts = 5;
    public static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    private readonly string _stateFilePath;
    private readonly TimeProvider _timeProvider;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public AdminLoginLockout(string stateFilePath, TimeProvider timeProvider)
    {
        _stateFilePath = Path.GetFullPath(stateFilePath);
        _timeProvider = timeProvider;
    }

    public async Task<AdminLoginAttemptResult> EvaluateAsync(
        bool usernameMatches,
        bool credentialsAreValid,
        CancellationToken cancellationToken = default)
    {
        if (!usernameMatches)
        {
            return AdminLoginAttemptResult.Rejected;
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            var state = await ReadStateAsync(cancellationToken);
            var now = _timeProvider.GetUtcNow();
            var hasPersistedAttempts = state.FailedAttempts > 0 || state.LockedUntilUtc.HasValue;

            if (state.LockedUntilUtc is { } lockedUntilUtc)
            {
                if (lockedUntilUtc > now)
                {
                    return AdminLoginAttemptResult.Rejected;
                }

                state = LockoutState.Empty;
            }

            if (credentialsAreValid)
            {
                if (hasPersistedAttempts)
                {
                    await WriteStateAsync(LockoutState.Empty, cancellationToken);
                }

                return AdminLoginAttemptResult.Succeeded;
            }

            var failedAttempts = state.FailedAttempts + 1;
            var lockedUntil = failedAttempts >= MaximumFailedAttempts
                ? now.Add(LockoutDuration)
                : (DateTimeOffset?)null;

            await WriteStateAsync(
                new LockoutState(failedAttempts, lockedUntil),
                cancellationToken);

            return AdminLoginAttemptResult.Rejected;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<LockoutState> ReadStateAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(_stateFilePath))
        {
            return LockoutState.Empty;
        }

        await using var stream = new FileStream(
            _stateFilePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            4096,
            FileOptions.Asynchronous);
        var state = await JsonSerializer.DeserializeAsync<LockoutState>(
            stream,
            cancellationToken: cancellationToken);

        if (state is null ||
            state.FailedAttempts < 0 ||
            state.FailedAttempts > MaximumFailedAttempts ||
            (state.FailedAttempts == MaximumFailedAttempts) != state.LockedUntilUtc.HasValue)
        {
            throw new InvalidDataException("The administrator login lockout state is invalid.");
        }

        return state;
    }

    private async Task WriteStateAsync(
        LockoutState state,
        CancellationToken cancellationToken)
    {
        var directory = Path.GetDirectoryName(_stateFilePath)
            ?? throw new InvalidOperationException("The login lockout state path has no parent directory.");
        Directory.CreateDirectory(directory);

        var temporaryPath = $"{_stateFilePath}.{Guid.NewGuid():N}.tmp";
        try
        {
            await using (var stream = new FileStream(
                             temporaryPath,
                             FileMode.CreateNew,
                             FileAccess.Write,
                             FileShare.None,
                             4096,
                             FileOptions.Asynchronous))
            {
                await JsonSerializer.SerializeAsync(
                    stream,
                    state,
                    cancellationToken: cancellationToken);
                await stream.FlushAsync(cancellationToken);
                stream.Flush(flushToDisk: true);
            }

            File.Move(temporaryPath, _stateFilePath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }

    private sealed record LockoutState(int FailedAttempts, DateTimeOffset? LockedUntilUtc)
    {
        public static LockoutState Empty { get; } = new(0, null);
    }
}
