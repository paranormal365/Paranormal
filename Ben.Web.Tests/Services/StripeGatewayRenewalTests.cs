using System.Net;
using System.Text;
using Ben.Data.WebApi.Services.Billing.StripeIntegration;
using Stripe;
using Xunit;

namespace Ben.Web.Tests.Services;

/// <summary>
/// What the real gateway sends Stripe for a renewal and a checkout, over a stub network (audit, 12/23/2026):
/// a payment already taken is found rather than taken again, and a second tab closes the first.
/// </summary>
public sealed class StripeGatewayRenewalTests
{
    private sealed record Sent(string Method, string Path, string Query, string Body, string? Key);

    private sealed class Network(Func<Sent, string> answer) : HttpMessageHandler
    {
        public readonly List<Sent> Requests = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var body = request.Content is null ? "" : WebUtility.UrlDecode(await request.Content.ReadAsStringAsync(ct));
            var sent = new Sent(request.Method.Method, request.RequestUri!.AbsolutePath, WebUtility.UrlDecode(request.RequestUri.Query), body,
                request.Headers.TryGetValues("Idempotency-Key", out var k) ? k.Single() : null);
            Requests.Add(sent);
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(answer(sent), Encoding.UTF8, "application/json") };
        }
    }

    private static StripeGateway Gateway(Network network)
        => new(new StripeClient("sk_test_stub", httpClient: new SystemNetHttpClient(new HttpClient(network), maxNetworkRetries: 0)));

    private static string List(string items) => $$"""{"object":"list","has_more":false,"url":"/v1/x","data":[{{items}}]}""";

    private static string Intent(string id, string status, string org = "org-1", string period = "p1", string payable = "29")
        => $$"""{"id":"{{id}}","object":"payment_intent","status":"{{status}}","metadata":{"ih_org":"{{org}}","ih_period_start":"{{period}}","ih_payable":"{{payable}}"} }""";

    private static StripeRenewalCharge Charge(string payable = "29", string card = "pm_1") => new(
        "cus_1", card, decimal.Parse(payable), "Renewal",
        new Dictionary<string, string> { ["ih_org"] = "org-1", ["ih_period_start"] = "p1", ["ih_payable"] = payable },
        "renew-1",
        RenewalOf: new Dictionary<string, string> { ["ih_org"] = "org-1", ["ih_period_start"] = "p1" });

    private static Network Stripe(string existing) => new(r => r.Method == "GET" ? List(existing) : Intent("pi_new", "succeeded"));

    [Fact]
    public async Task A_payment_stripe_already_took_for_the_period_is_found_and_not_taken_again()
    {
        // The price moved after the first payment; what is recorded is what was paid.
        var network = Stripe(Intent("pi_old", "succeeded", payable: "19"));

        var outcome = await Gateway(network).ChargeSavedCardAsync(Charge("29"), default);

        Assert.True(outcome.Succeeded);
        Assert.Equal("pi_old", outcome.PaymentIntentRef);
        Assert.Equal("19", outcome.PaidFor!["ih_payable"]);
        Assert.DoesNotContain(network.Requests, r => r.Method == "POST");
    }

    [Fact]
    public async Task A_payment_still_going_through_is_waited_for()
    {
        var network = Stripe(Intent("pi_old", "processing"));

        var outcome = await Gateway(network).ChargeSavedCardAsync(Charge(), default);

        Assert.False(outcome.Succeeded);
        Assert.DoesNotContain(network.Requests, r => r.Method == "POST");
    }

    [Fact]
    public async Task Another_period_another_group_and_a_declined_try_do_not_count_as_paid()
    {
        var network = Stripe(string.Join(',', Intent("pi_a", "succeeded", period: "p0"), Intent("pi_b", "succeeded", org: "org-2"),
            Intent("pi_c", "requires_payment_method")));

        var outcome = await Gateway(network).ChargeSavedCardAsync(Charge(), default);

        Assert.Equal("pi_new", outcome.PaymentIntentRef);
        Assert.Contains("customer=cus_1", network.Requests[0].Query);
    }

    [Fact]
    public async Task The_same_try_keeps_its_key_and_a_new_card_or_price_gets_its_own()
    {
        var network = Stripe("");
        var gateway = Gateway(network);

        await gateway.ChargeSavedCardAsync(Charge(), default);
        await gateway.ChargeSavedCardAsync(Charge(), default);
        await gateway.ChargeSavedCardAsync(Charge(card: "pm_2"), default);
        await gateway.ChargeSavedCardAsync(Charge("39"), default);
        await gateway.ChargeSavedCardAsync(Charge() with { RenewalOf = null }, default);

        var keys = network.Requests.Where(r => r.Method == "POST").Select(r => r.Key!).ToList();
        Assert.Equal(keys[0], keys[1]);
        Assert.StartsWith("renew-1-", keys[0]);
        Assert.Equal(3, new[] { keys[0], keys[2], keys[3] }.Distinct().Count());
        Assert.Equal("renew-1", keys[4]);   // a one-off charge keeps the key it was given
    }

    private static Network Checkout() => new(r => r switch
    {
        { Method: "GET" } => List("""{"id":"cs_same","object":"checkout.session","metadata":{"ih_only_one":"plan-1"}},{"id":"cs_other","object":"checkout.session","metadata":{"ih_only_one":"ghostwalk-1"}},{"id":"cs_credits","object":"checkout.session","metadata":{}}"""),
        { Path: "/v1/customers" } => """{"id":"cus_1","object":"customer"}""",
        _ => """{"id":"cs_new","object":"checkout.session","url":"https://checkout.test/new"}""",
    });

    private static StripeCheckoutSpec Spec(string? onlyOne) => new(Guid.Parse("11111111-1111-1111-1111-111111111111"), "Night Shift", null,
        29m, 0m, "Plan", "https://t/s", "https://t/c", new Dictionary<string, string>(), onlyOne);

    [Fact]
    public async Task Opening_a_second_checkout_closes_the_first_for_the_same_thing_only()
    {
        var network = Checkout();

        await Gateway(network).CreateCheckoutSessionAsync(Spec("plan-1"), default);
        await Gateway(network).CreateCheckoutSessionAsync(Spec("plan-1"), default);

        var closed = network.Requests.Where(r => r.Path.EndsWith("/expire")).Select(r => r.Path).Distinct();
        Assert.Equal("/v1/checkout/sessions/cs_same/expire", Assert.Single(closed));
        Assert.Contains("ih_only_one", network.Requests.First(r => r.Path == "/v1/checkout/sessions" && r.Method == "POST").Body);
        // Both tabs get one customer, or the second could not see the first one's checkout.
        Assert.Single(network.Requests.Where(r => r.Path == "/v1/customers").Select(r => r.Key).Distinct());
    }

    [Fact]
    public async Task Buying_credits_twice_on_purpose_closes_nothing()
    {
        var network = Checkout();

        await Gateway(network).CreateCheckoutSessionAsync(Spec(null), default);

        Assert.DoesNotContain(network.Requests, r => r.Path.EndsWith("/expire"));
    }
}
