using System.Runtime.CompilerServices;
using Microsoft.JSInterop;

namespace PartoBita.DesignSystem.Blazor.Components;

/// <summary>
/// Lazily imports <c>_content/PartoBita.DesignSystem.Blazor/design-system.js</c> once per JS runtime (per circuit on Blazor
/// Server, once on WebAssembly) and exposes the helpers the components need. Every call is a no-op
/// while prerendering, when no JS runtime is available yet.
/// </summary>
internal static class DesignSystemJs
{
    private const string ModulePath = "./_content/PartoBita.DesignSystem.Blazor/design-system.js";

    private static readonly ConditionalWeakTable<IJSRuntime, Task<IJSObjectReference?>> Modules = new();

    /// <summary>
    /// The module reference, or <see langword="null"/> when JS interop is not usable: while prerendering
    /// (no JS runtime yet) or after the circuit closed. Both are normal, so every caller treats them as a
    /// no-op rather than an error.
    /// </summary>
    private static async Task<IJSObjectReference?> ModuleAsync(IJSRuntime js)
    {
        var module = await Modules.GetValue(js, static runtime => ImportAsync(runtime));

        // Do not keep a failed import cached: a component that is prerendered and then becomes
        // interactive on the same runtime must still get the module on its next call.
        if (module is null) Modules.Remove(js);

        return module;
    }

    private static async Task<IJSObjectReference?> ImportAsync(IJSRuntime js)
    {
        try
        {
            return await js.InvokeAsync<IJSObjectReference>("import", ModulePath);
        }
        catch (Exception e) when (e is JSDisconnectedException or InvalidOperationException or TaskCanceledException)
        {
            // Prerendering or a closed circuit: JS is genuinely unavailable, callers no-op.
            return null;
        }
    }

    public static async ValueTask InvokeVoidAsync(IJSRuntime js, string identifier, params object?[] args)
    {
        if (await ModuleAsync(js) is not { } module) return;
        try
        {
            await module.InvokeVoidAsync(identifier, args);
        }
        catch (JSDisconnectedException)
        {
            // Circuit gone (page closed); nothing left to update.
        }
        catch (InvalidOperationException)
        {
            // Prerendering: JS interop is not available until the component is interactive.
        }
        catch (TaskCanceledException)
        {
        }
    }

    public static async ValueTask<T?> InvokeAsync<T>(IJSRuntime js, string identifier, params object?[] args)
    {
        if (await ModuleAsync(js) is not { } module) return default;
        try
        {
            return await module.InvokeAsync<T>(identifier, args);
        }
        catch (Exception e) when (e is JSDisconnectedException or InvalidOperationException or TaskCanceledException)
        {
            return default;
        }
    }
}
