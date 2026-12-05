using System.Net;
using System.Text.RegularExpressions;
using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Data.Seed;
using EduHub.Tests.Integration.Auth;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EduHub.Tests.Integration.Commerce;

/// <summary>
/// Student commerce pages (cart, checkout status, orders, receipts) against the real app with a fake Stripe gateway.
/// </summary>
public class CommerceUiTests : IClassFixture<EduHubWebFactory>
{
    private const string EmptyCartText = "Your cart is empty";
    private const string UnavailableText = "Online payment is unavailable right now";
    private static readonly Uri Origin = new("https://localhost");
    private readonly EduHubWebFactory _factory;

    public CommerceUiTests(EduHubWebFactory factory) => _factory = factory;

    private HttpClient NewClient() => _factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = Origin,
        AllowAutoRedirect = false
    });

    [Fact]
    public async Task Anonymous_requests_to_student_commerce_pages_redirect_to_login()
    {
        using var client = NewClient();

        Assert.True(IsRedirectToLogin(await client.GetAsync("/cart")));
        Assert.True(IsRedirectToLogin(await client.GetAsync("/orders")));
        Assert.True(IsRedirectToLogin(await client.GetAsync("/orders/SOMERECEIPT")));
    }

    [Fact]
    public async Task Add_to_cart_without_antiforgery_token_is_rejected()
    {
        var (_, email) = await NewStudentAsync();
        using var client = await LoggedInAsync(email);
        var graph = await PublishedGraphAsync(0);

        var response = await client.PostAsync($"/cart/add?courseId={graph.CourseId}",
            new FormUrlEncodedContent(new Dictionary<string, string>()));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Add_to_cart_with_token_redirects_to_cart_and_shows_course()
    {
        var (studentId, email) = await NewStudentAsync();
        var graph = await PublishedGraphAsync(studentId);
        using var client = await LoggedInAsync(email);

        var response = await PostFormAsync(client, "/cart", $"/cart/add?courseId={graph.CourseId}", new Dictionary<string, string>());

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/cart", Location(response));

        var cart = await client.GetStringAsync("/cart");
        Assert.Contains($"Course {graph.Tag}", cart);
    }

    [Fact]
    public async Task Empty_cart_shows_empty_state()
    {
        var (_, email) = await NewStudentAsync();
        using var client = await LoggedInAsync(email);

        var html = await client.GetStringAsync("/cart");

        Assert.Contains(EmptyCartText, html);
    }

    [Fact]
    public async Task Checkout_redirects_with_303_to_provider_and_keeps_cart_until_paid()
    {
        var (studentId, email) = await NewStudentAsync();
        var graph = await PublishedGraphAsync(studentId);
        using var client = await LoggedInAsync(email);
        await AddToCartAsync(client, graph.CourseId);

        var response = await PostFormAsync(client, "/cart", "/checkout", new Dictionary<string, string>());

        Assert.Equal(HttpStatusCode.SeeOther, response.StatusCode);
        var location = Location(response);
        Assert.NotNull(location);
        Assert.StartsWith("https://checkout.test/", location);
        var orderId = int.Parse(location![(location.LastIndexOf('/') + 1)..]);

        var order = await _factory.QueryAsync(sp => sp.GetRequiredService<ApplicationDbContext>()
            .Orders.AsNoTracking().SingleAsync(o => o.OrderId == orderId));
        Assert.Equal(OrderStatus.Pending, order.Status);
        Assert.Equal($"cs_fake_{orderId}", order.StripeSessionId);

        // The cart is cleared only after payment is confirmed (FR-PAY-09).
        var cart = await client.GetStringAsync("/cart");
        Assert.Contains($"Course {graph.Tag}", cart);
    }

    [Fact]
    public async Task Checkout_provider_failure_keeps_cart_and_shows_error()
    {
        var (studentId, email) = await NewStudentAsync();
        var graph = await PublishedGraphAsync(studentId);
        using var client = await LoggedInAsync(email);
        await AddToCartAsync(client, graph.CourseId);

        _factory.PaymentGateway.FailCheckout = true;
        try
        {
            var response = await PostFormAsync(client, "/cart", "/checkout", new Dictionary<string, string>());

            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Contains("/cart", Location(response));
        }
        finally
        {
            _factory.PaymentGateway.FailCheckout = false;
        }

        var cart = await client.GetStringAsync("/cart");
        Assert.Contains(UnavailableText, cart);
        Assert.Contains($"Course {graph.Tag}", cart);
    }

    [Fact]
    public async Task Zero_total_coupon_checkout_is_paid_without_provider_and_goes_to_success()
    {
        var (studentId, email) = await NewStudentAsync();
        var graph = await PublishedGraphAsync(studentId);
        var couponCode = await _factory.QueryAsync(async sp =>
            (await CommerceFixtures.AddCouponAsync(sp.GetRequiredService<ApplicationDbContext>(), usageLimit: 5, discountPercent: 100m)).Code);
        using var client = await LoggedInAsync(email);
        await AddToCartAsync(client, graph.CourseId);

        var couponResponse = await PostFormAsync(client, "/cart", "/cart/coupon", new Dictionary<string, string> { ["code"] = couponCode });
        Assert.Equal(HttpStatusCode.Redirect, couponResponse.StatusCode);

        var response = await PostFormAsync(client, "/cart", "/checkout", new Dictionary<string, string>());

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/checkout/success?order=", Location(response));

        var success = await client.GetStringAsync(Location(response)!);
        Assert.Contains("data-status=\"Paid\"", success);
    }

    [Fact]
    public async Task Rejected_replacement_coupon_keeps_active_coupon_identified_and_input_empty()
    {
        var (studentId, email) = await NewStudentAsync();
        var graph = await PublishedGraphAsync(studentId);
        var couponCode = await _factory.QueryAsync(async sp =>
            (await CommerceFixtures.AddCouponAsync(sp.GetRequiredService<ApplicationDbContext>(), usageLimit: 5, discountPercent: 10m)).Code);
        using var client = await LoggedInAsync(email);
        await AddToCartAsync(client, graph.CourseId);
        await PostFormAsync(client, "/cart", "/cart/coupon", new Dictionary<string, string> { ["code"] = couponCode });

        var rejected = await PostFormAsync(client, "/cart", "/cart/coupon", new Dictionary<string, string> { ["code"] = "NOT-A-REAL-CODE" });
        Assert.Equal(HttpStatusCode.Redirect, rejected.StatusCode);

        var html = await client.GetStringAsync("/cart");

        Assert.Contains($"Active coupon: <strong>{couponCode}</strong>", html);
        Assert.Contains($"<span class=\"badge text-bg-light\">{couponCode}</span>", html);
        Assert.DoesNotContain("value=\"NOT-A-REAL-CODE\"", html);
        Assert.DoesNotContain("value=\"" + couponCode + "\"", html);
    }

    [Fact]
    public async Task Success_page_for_pending_order_renders_polling_markup()
    {
        var (studentId, email) = await NewStudentAsync();
        var graph = await PublishedGraphAsync(studentId);
        var order = await AddOrderAsync(graph, OrderStatus.Pending);
        using var client = await LoggedInAsync(email);

        var html = await client.GetStringAsync($"/checkout/success?order={order.OrderId}");

        Assert.Contains("id=\"checkout-status\"", html);
        Assert.Contains($"data-poll-url=\"/orders/{order.ReceiptNumber}/status\"", html);
        Assert.Contains("checkout-status.js", html);
    }

    [Fact]
    public async Task Cancel_page_for_expired_order_says_so()
    {
        var (studentId, email) = await NewStudentAsync();
        var graph = await PublishedGraphAsync(studentId);
        var order = await AddOrderAsync(graph, OrderStatus.Expired);
        using var client = await LoggedInAsync(email);

        var html = await client.GetStringAsync($"/checkout/cancel?order={order.OrderId}");

        Assert.Contains("This checkout has expired", html);
    }

    [Fact]
    public async Task Other_students_orders_return_404_for_receipt_status_and_checkout_pages()
    {
        var (_, email) = await NewStudentAsync();
        var (otherId, _) = await NewStudentAsync();
        var otherGraph = await PublishedGraphAsync(otherId);
        var order = await AddOrderAsync(otherGraph, OrderStatus.Paid);
        using var client = await LoggedInAsync(email);

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/orders/{order.ReceiptNumber}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/orders/{order.ReceiptNumber}/status")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/checkout/success?order={order.OrderId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/checkout/cancel?order={order.OrderId}")).StatusCode);
    }

    [Fact]
    public async Task Owned_order_status_is_json_and_not_cached()
    {
        var (studentId, email) = await NewStudentAsync();
        var graph = await PublishedGraphAsync(studentId);
        var order = await AddOrderAsync(graph, OrderStatus.Paid);
        using var client = await LoggedInAsync(email);

        var response = await client.GetAsync($"/orders/{order.ReceiptNumber}/status");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Contains("\"status\"", body);
        Assert.Contains("\"refundedTotal\"", body);
    }

    [Fact]
    public async Task Owned_receipt_renders_receipt_number()
    {
        var (studentId, email) = await NewStudentAsync();
        var graph = await PublishedGraphAsync(studentId);
        var order = await AddOrderAsync(graph, OrderStatus.Paid);
        using var client = await LoggedInAsync(email);

        var html = await client.GetStringAsync($"/orders/{order.ReceiptNumber}");

        Assert.Contains(order.ReceiptNumber, html);
        Assert.Contains("eh-no-print", html);
    }

    [Fact]
    public async Task Owned_partially_refunded_receipt_shows_readable_status_label()
    {
        var (studentId, email) = await NewStudentAsync();
        var graph = await PublishedGraphAsync(studentId);
        var order = await AddOrderAsync(graph, OrderStatus.PartiallyRefunded);
        using var client = await LoggedInAsync(email);

        var html = await client.GetStringAsync($"/orders/{order.ReceiptNumber}");

        Assert.Contains(">Partially refunded</span>", html);
        Assert.DoesNotContain(">PartiallyRefunded</span>", html);
        Assert.Contains("class=\"row mx-0 eh-receipt-meta\"", html);
    }

    [Fact]
    public async Task Orders_list_shows_only_the_students_own_orders()
    {
        var (studentId, email) = await NewStudentAsync();
        var (otherId, _) = await NewStudentAsync();
        var graph = await PublishedGraphAsync(studentId);
        var otherGraph = await PublishedGraphAsync(otherId);
        var mine = await AddOrderAsync(graph, OrderStatus.Paid);
        var theirs = await AddOrderAsync(otherGraph, OrderStatus.Paid);
        using var client = await LoggedInAsync(email);

        var html = await client.GetStringAsync("/orders");

        Assert.Contains(mine.ReceiptNumber, html);
        Assert.DoesNotContain(theirs.ReceiptNumber, html);
    }

    // ---- helpers ----

    private async Task<(int StudentId, string Email)> NewStudentAsync()
    {
        var email = $"student-{Guid.NewGuid():N}@eduhub.test";
        var id = await _factory.CreateUserAsync(email, RoleNames.Student, confirmed: true);
        return (id, email);
    }

    /// <summary>
    /// Seeds a published course and reassigns ownership of the cart/order graph to <paramref name="studentId"/>.
    /// A Tag-based title lets tests assert on the course without a catalog page.
    /// </summary>
    private async Task<CourseGraph> PublishedGraphAsync(int studentId)
    {
        return await _factory.QueryAsync(async sp =>
        {
            var db = sp.GetRequiredService<ApplicationDbContext>();
            var seeded = await CommerceFixtures.SeedGraphAsync(db);
            await db.Courses.Where(c => c.CourseId == seeded.CourseId).ExecuteUpdateAsync(s => s
                .SetProperty(c => c.Status, CourseStatus.Published)
                .SetProperty(c => c.PublishedAtUtc, DateTime.UtcNow));
            var title = await db.Courses.AsNoTracking().Where(c => c.CourseId == seeded.CourseId).Select(c => c.Title).SingleAsync();
            var tag = title["Course ".Length..];
            return new CourseGraph(seeded with { StudentId = studentId }, tag);
        });
    }

    private async Task<Order> AddOrderAsync(CourseGraph graph, OrderStatus status) => await _factory.QueryAsync(sp =>
        CommerceFixtures.AddOrderAsync(sp.GetRequiredService<ApplicationDbContext>(), graph.Ids, status));

    private async Task<HttpClient> LoggedInAsync(string email)
    {
        var client = NewClient();
        var response = await LoginAsync(client, email, EduHubWebFactory.TestPassword);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return client;
    }

    private static async Task AddToCartAsync(HttpClient client, int courseId)
    {
        var response = await PostFormAsync(client, "/cart", $"/cart/add?courseId={courseId}", new Dictionary<string, string>());
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    private static string? Location(HttpResponseMessage response) => response.Headers.Location?.ToString();

    private static bool IsRedirectToLogin(HttpResponseMessage response) =>
        response.StatusCode == HttpStatusCode.Redirect && Location(response)!.Contains("/Account/Login", StringComparison.OrdinalIgnoreCase);

    private static async Task<string> AntiforgeryTokenAsync(HttpClient client, string formPath)
    {
        var html = await client.GetStringAsync(formPath);
        var match = Regex.Match(html,
            "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"|value=\"([^\"]+)\"[^>]*name=\"__RequestVerificationToken\"");
        Assert.True(match.Success, $"Antiforgery token not found on {formPath}");
        return match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value;
    }

    private static async Task<HttpResponseMessage> PostFormAsync(
        HttpClient client, string formPath, string postPath, IDictionary<string, string> fields)
    {
        var body = new Dictionary<string, string>(fields)
        {
            ["__RequestVerificationToken"] = await AntiforgeryTokenAsync(client, formPath)
        };
        return await client.PostAsync(postPath, new FormUrlEncodedContent(body));
    }

    private static Task<HttpResponseMessage> LoginAsync(HttpClient client, string email, string password) =>
        PostFormAsync(client, "/Account/Login", "/Account/Login", new Dictionary<string, string>
        {
            ["Email"] = email,
            ["Password"] = password,
            ["RememberMe"] = "false",
            ["ReturnUrl"] = string.Empty
        });

    private sealed record CourseGraph(GraphIds Ids, string Tag)
    {
        public int CourseId => Ids.CourseId;
    }
}
