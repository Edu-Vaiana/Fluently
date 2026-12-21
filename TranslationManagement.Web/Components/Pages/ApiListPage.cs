using System.Text.Json;
using Microsoft.AspNetCore.Components;

namespace TranslationManagement.Web.Components.Pages;

public abstract class ApiListPage<TItem> : ComponentBase, IDisposable
{
    private readonly CancellationTokenSource _disposeTokenSource = new();

    [Inject]
    private ILogger<ApiListPage<TItem>> Logger { get; set; } = default!;

    protected TItem[] Items { get; private set; } = [];
    protected bool IsLoading { get; private set; } = true;
    protected bool LoadFailed { get; private set; }

    protected abstract Task<TItem[]> LoadItemsAsync(CancellationToken cancellationToken);

    protected override async Task OnInitializedAsync()
    {
        var cancellationToken = _disposeTokenSource.Token;

        try
        {
            Items = await LoadItemsAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception exception) when (
            exception is HttpRequestException or JsonException or OperationCanceledException)
        {
            Logger.LogError(exception, "Failed to load {ItemType} items from the API.", typeof(TItem).Name);
            LoadFailed = true;
        }
        finally
        {
            IsLoading = false;
        }
    }

    public void Dispose()
    {
        _disposeTokenSource.Cancel();
        _disposeTokenSource.Dispose();
    }
}
