using System;
using MackySoft.Yggdrasil.Diagnostics;
using MackySoft.Yggdrasil.Identifiers;
using Xunit;

namespace MackySoft.Yggdrasil.Tests;

public sealed class BehaviorResultContractTests
{
    [Fact]
    public void Default_results_are_failures_with_shared_invalid_state_diagnostics ()
    {
        BehaviorResult defaultResult = default;
        BehaviorResult<string> defaultGenericResult = default;

        Assert.False(defaultResult.IsSuccess);
        Assert.False(defaultGenericResult.IsSuccess);
        Assert.Same(defaultResult.Diagnostics, defaultGenericResult.Diagnostics);
        Assert.Single(defaultResult.Diagnostics);
        Assert.Equal(BehaviorDiagnosticKind.InvalidState, defaultResult.Diagnostics[0].Kind);
        Assert.Throws<InvalidOperationException>(() => _ = defaultGenericResult.Value);
    }

    [Fact]
    public void Explicit_success_results_are_distinct_from_default_results_including_null_values ()
    {
        BehaviorResult success = BehaviorResult.Success();
        BehaviorResult<string> valueSuccess = BehaviorResult<string>.Success("value");
        BehaviorResult<string?> nullSuccess = BehaviorResult<string?>.Success(null);

        Assert.True(success.IsSuccess);
        Assert.Empty(success.Diagnostics);
        Assert.True(valueSuccess.IsSuccess);
        Assert.Empty(valueSuccess.Diagnostics);
        Assert.Equal("value", valueSuccess.Value);
        Assert.Equal("value", valueSuccess.GetValueOrThrow());
        Assert.True(nullSuccess.IsSuccess);
        Assert.Empty(nullSuccess.Diagnostics);
        Assert.Null(nullSuccess.Value);
        Assert.Null(nullSuccess.GetValueOrThrow());
    }

    [Fact]
    public void Explicit_failures_expose_their_diagnostics_and_reject_generic_values ()
    {
        BehaviorDiagnostic diagnostic = new(BehaviorDiagnosticKind.InvalidDefinition, "invalid");
        BehaviorResult failure = BehaviorResult.Failure(diagnostic);
        BehaviorResult<string> genericFailure = BehaviorResult<string>.Failure(diagnostic);

        Assert.False(failure.IsSuccess);
        Assert.Same(diagnostic, Assert.Single(failure.Diagnostics));
        Assert.False(genericFailure.IsSuccess);
        Assert.Same(diagnostic, Assert.Single(genericFailure.Diagnostics));
        Assert.Throws<InvalidOperationException>(() => _ = genericFailure.Value);
    }

    [Fact]
    public void Failure_rejects_null_diagnostics_from_both_public_result_entry_points ()
    {
        BehaviorDiagnostic[] diagnostics = new BehaviorDiagnostic[1];

        Assert.NotNull(Record.Exception(() => BehaviorResult.Failure(diagnostics)));
        Assert.NotNull(Record.Exception(() => BehaviorResult<string>.Failure(diagnostics)));
    }

    [Fact]
    public void Get_value_or_throw_reports_diagnostic_kind_message_and_affected_path ()
    {
        BehaviorResult<string> result = BehaviorResult<string>.Failure(
            new BehaviorDiagnostic(
                BehaviorDiagnosticKind.InvalidTask,
                "The resolver returned null.",
                new NodeId(Guid.NewGuid()),
                "root/1"));

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(result.GetValueOrThrow);

        Assert.Contains("InvalidTask", exception.Message);
        Assert.Contains("The resolver returned null.", exception.Message);
        Assert.Contains("root/1", exception.Message);
    }
}
