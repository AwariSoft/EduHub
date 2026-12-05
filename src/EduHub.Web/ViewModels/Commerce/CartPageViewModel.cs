using EduHub.Services.Commerce;

namespace EduHub.Web.ViewModels.Commerce;

/// <summary>Cart page: the server-priced quote plus the currency used for display.</summary>
public sealed record CartPageViewModel(CartQuote Quote, string Currency);
