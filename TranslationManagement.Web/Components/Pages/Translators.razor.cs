using Microsoft.AspNetCore.Components;

namespace TranslationManagement.Web.Components.Pages;

public partial class Translators
{
    [Inject]
    private TranslationManagementClient Client { get; set; } = default!;

    protected override Task<Translator[]> LoadItemsAsync(CancellationToken cancellationToken) =>
        Client.GetTranslatorsAsync(cancellationToken);
}
