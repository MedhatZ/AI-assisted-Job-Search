using FluentAssertions;
using JobAgent.Application.Automation;
using JobAgent.Application.Options;
using JobAgent.Domain.Enums;
using JobAgent.Infrastructure.Persistence;
using JobAgent.Infrastructure.Phase7;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace JobAgent.Tests.Phase7;

public sealed class Phase7Tests
{
    [Fact]
    public void SubmissionGate_ProductionTestMode_OverridesExternalEnablement()
    {
        var gate = new SubmissionGate(
            Options.Create(new ApplicationAutomationOptions { Enabled = true, ExternalSubmissionEnabled = true }),
            Options.Create(new ProductionTestOptions { Enabled = true }));
        gate.CanExternallySubmit.Should().BeFalse();
        gate.BlockReason.Should().Contain("ProductionTestMode");
    }

    [Fact]
    public void SubmissionGate_RequiresExplicitExternalEnablement()
    {
        var gate = new SubmissionGate(
            Options.Create(new ApplicationAutomationOptions { Enabled = true, ExternalSubmissionEnabled = false }),
            Options.Create(new ProductionTestOptions { Enabled = false }));
        gate.CanExternallySubmit.Should().BeFalse();
    }

    [Fact]
    public async Task OperationalAlerts_DeduplicateByFingerprint()
    {
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var service = new OperationalAlertService(db);
        await service.RaiseAsync(AlertType.MailboxFailure, AlertSeverity.Warning, "Mailbox", "failed", "mailbox-failure");
        var alert = await service.RaiseAsync(AlertType.MailboxFailure, AlertSeverity.Critical, "Mailbox", "failed again", "mailbox-failure");
        (await service.ListActiveAsync()).Should().ContainSingle();
        alert.OccurrenceCount.Should().Be(2);
        alert.Severity.Should().Be(AlertSeverity.Critical);
    }
}
