namespace MusselGantt.Internal;

using Microsoft.AspNetCore.Components;

internal abstract class GanttItems<T> : ComponentBase
    where T : class
{
    private T? rendered;

    [Parameter]
    [EditorRequired]
    public T Items { get; set; } = default!;

    public override Task SetParametersAsync(ParameterView parameters)
    {
        Items = parameters.GetValueOrDefault<T>(nameof(Items))!;
        if (!ReferenceEquals(Items, rendered))
        {
            rendered = Items;
            StateHasChanged();
        }

        return Task.CompletedTask;
    }
}
