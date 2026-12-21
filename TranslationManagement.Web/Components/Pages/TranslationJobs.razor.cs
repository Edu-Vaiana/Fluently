using System.Text.Json;
using Microsoft.AspNetCore.Components;

namespace TranslationManagement.Web.Components.Pages;

public partial class TranslationJobs
{
    private const int PageSize = 10;
    private string _selectedStatus = "";
    private int _page = 1;
    private JobsPage? _jobs;
    private bool _isLoading = true;
    private bool _loadFailed;
    private CancellationTokenSource? _loadCancellation;

    [Inject]
    private TranslationManagementClient Client { get; set; } = default!;

    [Inject]
    private ILogger<TranslationJobs> Logger { get; set; } = default!;

    protected override Task OnInitializedAsync() => LoadJobsAsync();

    private Task OnStatusChangedAsync()
    {
        _page = 1;
        return LoadJobsAsync();
    }

    private Task PreviousPageAsync()
    {
        _page--;
        return LoadJobsAsync();
    }

    private Task NextPageAsync()
    {
        _page++;
        return LoadJobsAsync();
    }

    private async Task LoadJobsAsync()
    {
        _loadCancellation?.Cancel();
        using var cancellation = new CancellationTokenSource();
        _loadCancellation = cancellation;
        _isLoading = true;
        _loadFailed = false;

        try
        {
            var jobs = await Client.GetJobsAsync(_selectedStatus, _page, PageSize, cancellation.Token);
            if (!cancellation.IsCancellationRequested)
            {
                _jobs = jobs;
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }
        catch (Exception exception) when (
            exception is HttpRequestException or JsonException or OperationCanceledException)
        {
            if (!cancellation.IsCancellationRequested)
            {
                Logger.LogError(exception, "Failed to load jobs from the API.");
                _loadFailed = true;
            }
        }
        finally
        {
            if (_loadCancellation == cancellation)
            {
                _loadCancellation = null;
                _isLoading = false;
            }
        }
    }

    public void Dispose() => _loadCancellation?.Cancel();
}
