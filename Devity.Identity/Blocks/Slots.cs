using System.Collections.Concurrent;
using System.Reflection;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Devity.Identity.Blocks;

// What the pages use: each slot renders the app's version of its block, with the same parameters. They are typed, one per
// block, so a page that sets a parameter that doesn't exist fails to compile.

public sealed class FrameSlot : AccountFrame
{
    [Inject] private DevityIdentityOptions Options { get; set; } = default!;
    protected override void BuildRenderTree(RenderTreeBuilder builder) => Slot.Render<AccountFrame>(builder, this, Options);
}

public sealed class SectionSlot : AccountSection
{
    [Inject] private DevityIdentityOptions Options { get; set; } = default!;
    protected override void BuildRenderTree(RenderTreeBuilder builder) => Slot.Render<AccountSection>(builder, this, Options);
}

public sealed class FieldSlot : AccountField
{
    [Inject] private DevityIdentityOptions Options { get; set; } = default!;
    protected override void BuildRenderTree(RenderTreeBuilder builder) => Slot.Render<AccountField>(builder, this, Options);
}

public sealed class CheckboxSlot : AccountCheckbox
{
    [Inject] private DevityIdentityOptions Options { get; set; } = default!;
    protected override void BuildRenderTree(RenderTreeBuilder builder) => Slot.Render<AccountCheckbox>(builder, this, Options);
}

public sealed class ButtonSlot : AccountButton
{
    [Inject] private DevityIdentityOptions Options { get; set; } = default!;
    protected override void BuildRenderTree(RenderTreeBuilder builder) => Slot.Render<AccountButton>(builder, this, Options);
}

public sealed class StatusSlot : AccountStatus
{
    [Inject] private DevityIdentityOptions Options { get; set; } = default!;
    protected override void BuildRenderTree(RenderTreeBuilder builder) => Slot.Render<AccountStatus>(builder, this, Options);
}

public sealed class NoticeSlot : AccountNotice
{
    [Inject] private DevityIdentityOptions Options { get; set; } = default!;
    protected override void BuildRenderTree(RenderTreeBuilder builder) => Slot.Render<AccountNotice>(builder, this, Options);
}

public sealed class ItemSlot : AccountItem
{
    [Inject] private DevityIdentityOptions Options { get; set; } = default!;
    protected override void BuildRenderTree(RenderTreeBuilder builder) => Slot.Render<AccountItem>(builder, this, Options);
}

public sealed class RecoveryCodesSlot : AccountRecoveryCodes
{
    [Inject] private DevityIdentityOptions Options { get; set; } = default!;
    protected override void BuildRenderTree(RenderTreeBuilder builder) => Slot.Render<AccountRecoveryCodes>(builder, this, Options);
}

public sealed class AuthenticatorKeySlot : AccountAuthenticatorKey
{
    [Inject] private DevityIdentityOptions Options { get; set; } = default!;
    protected override void BuildRenderTree(RenderTreeBuilder builder) => Slot.Render<AccountAuthenticatorKey>(builder, this, Options);
}

internal static class Slot
{
    private static readonly ConcurrentDictionary<Type, PropertyInfo[]> Parameters = new();

    public static void Render<TBlock>(RenderTreeBuilder builder, TBlock slot, DevityIdentityOptions options)
        where TBlock : ComponentBase
    {
        builder.OpenComponent(0, options.Blocks[typeof(TBlock)]);
        foreach (var parameter in Parameters.GetOrAdd(typeof(TBlock), FindParameters))
            builder.AddComponentParameter(1, parameter.Name, parameter.GetValue(slot));
        builder.CloseComponent();
    }

    private static PropertyInfo[] FindParameters(Type block) =>
        [.. block.GetProperties().Where(property => property.IsDefined(typeof(ParameterAttribute), inherit: true))];
}
