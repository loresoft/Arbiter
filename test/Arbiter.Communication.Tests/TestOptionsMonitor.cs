using Microsoft.Extensions.Options;

namespace Arbiter.Communication.Tests;

/// <summary>
/// An <see cref="IOptionsMonitor{TOptions}"/> that returns <see cref="CurrentValue"/> for every name.
/// Set <see cref="CurrentValue"/> to simulate a configuration reload.
/// </summary>
internal sealed class TestOptionsMonitor<TOptions>(TOptions currentValue) : IOptionsMonitor<TOptions>
{
    public TOptions CurrentValue { get; set; } = currentValue;

    public TOptions Get(string? name) => CurrentValue;

    public IDisposable? OnChange(Action<TOptions, string?> listener) => null;
}
