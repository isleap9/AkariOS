using AkariOS.Core.Abstractions;
using AkariOS.Core.Settings;
using AkariOS.Foundation.Engine.Settings;

namespace AkariOS.Core.Tests;

public sealed class SystemBackupTests
{
    private sealed class FakeEnvironment : ISystemRestoreEnvironment
    {
        public string SystemDriveRoot => "C:\\";
        public bool Enabled { get; set; } = true;
        public int EnabledTimes { get; private set; }
        public int ShadowChecks { get; private set; }
        public List<string> Points { get; } = [];
        public int VisibleAfter { get; set; }

        public bool IsEnabledForC() => Enabled;

        public Task<bool> EnableForCAsync(CancellationToken cancellationToken = default)
        {
            EnabledTimes++;
            Enabled = true;
            return Task.FromResult(true);
        }

        public Task DisableForCAsync(CancellationToken cancellationToken = default)
        {
            Enabled = false;
            return Task.CompletedTask;
        }

        public Task<DateTime?> FindRestorePointAsync(string description, CancellationToken cancellationToken = default)
        {
            var found = Points.Contains(description) && VisibleAfter-- <= 0;
            return Task.FromResult(found ? (DateTime?)new DateTime(2026, 12, 25, 14, 3, 9) : null);
        }

        public Task EnsureSufficientShadowStorageAsync(CancellationToken cancellationToken = default)
        {
            ShadowChecks++;
            return Task.CompletedTask;
        }
    }

    private sealed class FakeApi(FakeEnvironment environment) : ISystemRestorePointApi
    {
        public bool Fail { get; set; }
        public int Status { get; set; }
        public List<string> Created { get; } = [];

        public (bool Success, int StatusCode, uint? SequenceNumber) CreateRestorePoint(string description)
        {
            if (Fail) return (false, Status, null);
            Created.Add(description);
            environment.Points.Add(description);
            return (true, 0, (uint)environment.Points.Count);
        }

        public int RemoveRestorePoint(uint sequenceNumber) => 0;
    }

    private sealed class Log : IAkariLogService
    {
        public List<string> Lines { get; } = [];
        public void Info(string message) => Lines.Add(message);
        public void Warning(string message) => Lines.Add(message);
        public void Error(string message, Exception? exception = null) => Lines.Add(message);
    }

    private static (SystemBackupService Service, FakeEnvironment Environment, FakeApi Api, Log Log) Make(bool enabled = true)
    {
        var environment = new FakeEnvironment { Enabled = enabled };
        var api = new FakeApi(environment);
        var log = new Log();
        var service = new SystemBackupService(environment, api, log, (_, _) => Task.CompletedTask, () => new DateTime(2026, 12, 25, 14, 3, 9));
        return (service, environment, api, log);
    }

    [Fact]
    public async Task Creates_with_the_native_api_after_checking_shadow_storage()
    {
        var (service, environment, api, _) = Make();
        var result = await service.CreateRestorePointAsync("AkariOS - test");
        Assert.True(result.Success);
        Assert.True(result.RestorePointCreated);
        Assert.False(result.TurnedOnSystemRestore);
        Assert.Equal(1, environment.ShadowChecks);
        Assert.Equal(0, environment.EnabledTimes);
        Assert.Equal(["AkariOS - test"], api.Created);
    }

    [Fact]
    public async Task Turns_protection_on_when_it_is_off_and_says_so()
    {
        var (service, environment, api, _) = Make(enabled: false);
        var result = await service.CreateRestorePointAsync("AkariOS - test");
        Assert.True(result.Success);
        Assert.True(result.TurnedOnSystemRestore);
        Assert.Equal(1, environment.EnabledTimes);
        Assert.True(environment.Enabled);
        Assert.Single(api.Created);
    }

    [Fact]
    public async Task Waits_for_the_point_to_appear_before_calling_it_verified()
    {
        var (service, environment, _, log) = Make();
        environment.VisibleAfter = 3;
        var result = await service.CreateRestorePointAsync("AkariOS - test");
        Assert.True(result.Success);
        Assert.Equal(3, log.Lines.Count(l => l.StartsWith("Restore point not yet visible", StringComparison.Ordinal)));
        Assert.Contains(log.Lines, l => l.Contains("verified on attempt 4/10", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Reports_windows_errors_and_that_protection_was_turned_on()
    {
        var (service, environment, api, _) = Make(enabled: false);
        api.Fail = true;
        api.Status = 1058;
        var result = await service.CreateRestorePointAsync("AkariOS - test");
        Assert.False(result.Success);
        Assert.True(result.TurnedOnSystemRestore);
        Assert.Equal("The Volume Shadow Copy service is disabled.", result.Message);
        Assert.Equal(1, environment.EnabledTimes);
    }

    [Fact]
    public async Task Gives_up_when_the_point_never_appears()
    {
        var (service, environment, _, _) = Make();
        environment.VisibleAfter = 100;
        var result = await service.CreateRestorePointAsync("AkariOS - test");
        Assert.False(result.Success);
        Assert.Equal("The restore point could not be verified after creation.", result.Message);
    }

    [Fact]
    public async Task Turning_protection_off_again_uses_the_environment()
    {
        var (service, environment, _, _) = Make(enabled: false);
        await service.CreateRestorePointAsync("AkariOS - test");
        await service.TurnOffSystemRestoreAsync();
        Assert.False(environment.Enabled);
    }
}
