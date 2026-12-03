using EduHub.Services.Catalog;

namespace EduHub.Web.ViewModels.Home;

public sealed record LandingPageViewModel(LandingCatalogDto Catalog, bool IsDesignPreview);
