using Stripe;
using Stripe.Checkout;

namespace Ben.Data.WebApi.Services.Billing.StripeIntegration;

/// <summary>Configuration for the Stripe integration. Absent keys mean the feature reports
/// itself unavailable — never a failed subscribe with a stack trace.</summary>
public sealed class StripeOptions
{
    public string? SecretKey { get; set; }
    public string? PublishableKey { get; set; }
    /// <summary>Signing secret for the webhook endpoint (whsec_…). Without it the webhook
    /// refuses everything — an unverified event is an instruction from a stranger.</summary>
    public string? WebhookSecret { get; set; }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(SecretKey);
}

/// <summary>Everything the checkout endpoint needs Stripe to know, computed by OUR billing
/// engine. Stripe prices nothing here — it is handed the amounts.</summary>
public sealed record StripeCheckoutSpec(
    Guid OrganizationId,
    string OrganizationName,
    string? ExistingCustomerRef,
    decimal Payable,
    decimal TaxAmount,
    string LineDescription,
    string SuccessUrl,
    string CancelUrl,
    IReadOnlyDictionary<string, string> Metadata,
    // Names the one thing being bought ("plan-<group>"), so opening a second checkout for it closes
    // the first. Null for things a person may buy twice on purpose, such as event credits.
    string? OnlyOne = null);

/// <summary>What checkout creation hands back: where to send the person, and the customer the
/// session was opened under (created on first use).</summary>
public sealed record StripeCheckoutHandle(string SessionUrl, string CustomerRef);

/// <summary>One off-session renewal charge: whose saved card, how much, and the frozen facts.</summary>
/// <param name="IdempotencyKey">Caps Stripe at ONE PaymentIntent per key however many times the
/// scheduler passes — the job derives it from subscription, period and day, so a crash between
/// charge and record cannot double-bill anybody.</param>
public sealed record StripeRenewalCharge(
    string CustomerRef,
    string PaymentMethodRef,
    decimal Total,
    string Description,
    IReadOnlyDictionary<string, string> Metadata,
    string IdempotencyKey,
    // The metadata that names the period being renewed. When given, a payment Stripe already took for
    // that period is found and returned instead of the card being charged again, and the key follows the
    // details of the charge. Null for a one-off charge, whose key is used exactly as written.
    IReadOnlyDictionary<string, string>? RenewalOf = null);

/// <summary>What an off-session charge came back as, reduced to what the job acts on.</summary>
/// <param name="Succeeded">True when the card was charged there and then. False is a decline or
/// an authentication demand — either way the money did not move and the lapse machinery owns
/// what happens next.</param>
/// <param name="PaidFor">Set when the payment was one Stripe had already taken for this period: what
/// that payment was for, which is what must be recorded even if the price has moved since.</param>
public sealed record StripeChargeOutcome(bool Succeeded, string PaymentIntentRef, string? FailureReason,
    IReadOnlyDictionary<string, string>? PaidFor = null);

/// <summary>A completed checkout, reduced to what fulfillment needs.</summary>
public sealed record StripeCompletedCheckout(
    string SessionId,
    string? PaymentIntentRef,
    string? CustomerRef,
    string? PaymentMethodRef,
    IReadOnlyDictionary<string, string> Metadata,
    // Storefront S4.6: what a store order's payment needs beyond the subscription path's facts.
    // The charge may be null (older API versions carry no latest_charge); the amount is null for a
    // checkout-session event, which carries none.
    string? ChargeRef = null,
    long? AmountReceivedCents = null);

/// <summary>
/// The seam between this API and Stripe's — everything that talks to their servers.
/// </summary>
/// <remarks>
/// An interface for the same reason the field sensors have one: the fulfillment logic must be
/// testable without a network, and a test that stubs "Stripe said the payment succeeded" is
/// exercising exactly the trust boundary the webhook crosses.
/// </remarks>
public interface IStripeGateway
{
    bool IsConfigured { get; }

    /// <summary>Opens a hosted Checkout session for one period's payment, card saved for
    /// off-session renewal.</summary>
    Task<StripeCheckoutHandle> CreateCheckoutSessionAsync(StripeCheckoutSpec spec, CancellationToken ct);

    /// <summary>Charges a saved card with nobody present — the renewal job's whole ask.</summary>
    Task<StripeChargeOutcome> ChargeSavedCardAsync(StripeRenewalCharge charge, CancellationToken ct);

    /// <summary>
    /// Verifies a webhook delivery's signature and returns the completed checkout it announces,
    /// or null for event types fulfillment does not care about.
    /// </summary>
    /// <exception cref="StripeException">The signature does not verify — the caller answers 400
    /// and Stripe retries or gives up; either way nothing unverified proceeds.</exception>
    StripeCompletedCheckout? ParseCompletedCheckout(string payload, string signatureHeader);
}

/// <summary>The real thing. Small on purpose: amounts and decisions arrive computed, so this is
/// translation, not logic.</summary>
public sealed partial class StripeGateway : IStripeGateway, IStoreStripeGateway
{
    private readonly StripeOptions _options;
    private readonly StripeClient? _client;

    public StripeGateway(Microsoft.Extensions.Options.IOptions<StripeOptions> options)
    {
        _options = options.Value;
        _client = _options.IsConfigured ? new StripeClient(_options.SecretKey) : null;
    }

    /// <summary>For tests: the real gateway over a client whose network is a stub.</summary>
    internal StripeGateway(StripeClient client)
    {
        _options = new StripeOptions();
        _client = client;
    }

    public bool IsConfigured => _client is not null;

    /// <summary>The metadata key a checkout for <see cref="StripeCheckoutSpec.OnlyOne"/> is found by.</summary>
    private const string OnlyOneKey = "ih_only_one";

    public async Task<StripeCheckoutHandle> CreateCheckoutSessionAsync(
        StripeCheckoutSpec spec, CancellationToken ct)
    {
        if (_client is null) throw new InvalidOperationException("Stripe is not configured.");

        // One Stripe customer per organization, forever. Idempotent by our own ref: reuse when
        // the subscription already carries one, create otherwise.
        var customerId = spec.ExistingCustomerRef;
        if (string.IsNullOrEmpty(customerId))
        {
            var customer = await new CustomerService(_client).CreateAsync(new CustomerCreateOptions
            {
                Name = spec.OrganizationName,
                Description = $"IsHaunted group {spec.OrganizationId}",
                Metadata = new() { ["organizationId"] = spec.OrganizationId.ToString() },
            },
            // Until the first payment lands we hold no customer id, so two tabs opened one after the other
            // used to make two customers, and the second could not see the first one's checkout. The key
            // gives them the same customer.
            spec.OnlyOne is null ? null : new RequestOptions
            {
                IdempotencyKey = $"customer-{spec.OnlyOne}-{Fingerprint([spec.OrganizationName, spec.OrganizationId.ToString()])}",
            }, ct);
            customerId = customer.Id;
        }

        var metadata = new Dictionary<string, string>(spec.Metadata);
        if (spec.OnlyOne is not null)
        {
            metadata[OnlyOneKey] = spec.OnlyOne;
            await CloseEarlierCheckoutsAsync(customerId, spec.OnlyOne, ct);
        }

        var lineItems = new List<SessionLineItemOptions>
        {
            new()
            {
                Quantity = 1,
                PriceData = new SessionLineItemPriceDataOptions
                {
                    Currency = "usd",
                    UnitAmount = (long)(spec.Payable * 100m),
                    ProductData = new SessionLineItemPriceDataProductDataOptions
                        { Name = spec.LineDescription },
                },
            },
        };
        if (spec.TaxAmount > 0m)
        {
            // Tax as its own visible line, computed by OUR TaxResolver and frozen in metadata —
            // Stripe Tax is deliberately not enrolled; two tax engines would disagree by a cent.
            lineItems.Add(new SessionLineItemOptions
            {
                Quantity = 1,
                PriceData = new SessionLineItemPriceDataOptions
                {
                    Currency = "usd",
                    UnitAmount = (long)(spec.TaxAmount * 100m),
                    ProductData = new SessionLineItemPriceDataProductDataOptions
                        { Name = "Sales tax" },
                },
            });
        }

        var session = await new SessionService(_client).CreateAsync(new SessionCreateOptions
        {
            Mode = "payment",
            Customer = customerId,
            LineItems = lineItems,
            SuccessUrl = spec.SuccessUrl,
            CancelUrl = spec.CancelUrl,
            Metadata = metadata,
            PaymentIntentData = new SessionPaymentIntentDataOptions
            {
                // The card is saved so the renewal job can charge it without the person present.
                SetupFutureUsage = "off_session",
                Metadata = metadata,
            },
        }, cancellationToken: ct);

        return new StripeCheckoutHandle(session.Url, customerId);
    }

    /// <summary>
    /// Closes this customer's unpaid checkouts for the same thing, so a tab left open can't be paid as well.
    /// </summary>
    private async Task CloseEarlierCheckoutsAsync(string customerId, string onlyOne, CancellationToken ct)
    {
        var sessions = new SessionService(_client);
        var open = await sessions.ListAsync(
            new SessionListOptions { Customer = customerId, Status = "open", Limit = 100 }, cancellationToken: ct);
        foreach (var earlier in open.Data.Where(s =>
                     s.Metadata is not null && s.Metadata.TryGetValue(OnlyOneKey, out var what) && what == onlyOne))
        {
            try { await sessions.ExpireAsync(earlier.Id, cancellationToken: ct); }
            catch (StripeException)
            {
                // Paid or closed in the moment between. If it was paid, fulfillment adds the second
                // payment's time after the first's, so nobody pays for the same days twice.
            }
        }
    }

    /// <summary>Whether Stripe already holds a payment for the period being renewed, and what it came to.</summary>
    /// <remarks>
    /// Asked before every renewal charge. A charge that went through while recording it failed left the
    /// period looking unpaid; the key protected it for a day at most, and not at all once the price, the
    /// member count or the card changed.
    /// </remarks>
    private async Task<StripeChargeOutcome?> AlreadyTakenAsync(StripeRenewalCharge charge, CancellationToken ct)
    {
        var options = new PaymentIntentListOptions
        {
            Customer = charge.CustomerRef, Limit = 100,
            Created = new DateRangeOptions { GreaterThanOrEqual = DateTime.UtcNow.AddDays(-60) },
        };
        await foreach (var intent in new PaymentIntentService(_client).ListAutoPagingAsync(options, cancellationToken: ct))
        {
            if (intent.Metadata is not { } facts
                || !charge.RenewalOf!.All(k => facts.TryGetValue(k.Key, out var v) && v == k.Value)) continue;
            if (intent.Status == "succeeded")
                return new StripeChargeOutcome(true, intent.Id, null, facts);
            if (intent.Status == "processing")
                return new StripeChargeOutcome(false, intent.Id, "processing");
        }
        return null;
    }

    /// <summary>
    /// The key for a renewal: the period's own, plus the details of this charge.
    /// </summary>
    /// <remarks>
    /// Stripe refuses a key sent again with anything different, so a new member, a new price or a new card
    /// used to block every retry for a day. With the details in it, the same charge is still only made
    /// once a day, and a changed one is a charge of its own.
    /// </remarks>
    private static string RenewalKey(StripeRenewalCharge charge)
        => $"{charge.IdempotencyKey}-{Fingerprint(
        [
            charge.CustomerRef, charge.PaymentMethodRef,
            charge.Total.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture), charge.Description,
            .. charge.Metadata.OrderBy(m => m.Key, StringComparer.Ordinal).Select(m => $"{m.Key}={m.Value}"),
        ])}";

    private static string Fingerprint(IEnumerable<string> parts)
        => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(string.Join('\n', parts))))[..16].ToLowerInvariant();

    public async Task<StripeChargeOutcome> ChargeSavedCardAsync(
        StripeRenewalCharge charge, CancellationToken ct)
    {
        if (_client is null) throw new InvalidOperationException("Stripe is not configured.");

        if (charge.RenewalOf is not null && await AlreadyTakenAsync(charge, ct) is { } already) return already;

        try
        {
            var intent = await new PaymentIntentService(_client).CreateAsync(
                new PaymentIntentCreateOptions
                {
                    Amount = (long)(charge.Total * 100m),
                    Currency = "usd",
                    Customer = charge.CustomerRef,
                    PaymentMethod = charge.PaymentMethodRef,
                    // The pair that makes this a merchant-initiated charge: confirmed now, with
                    // the person absent. A card demanding fresh authentication fails here rather
                    // than waiting on a screen nobody is looking at.
                    Confirm = true,
                    OffSession = true,
                    Description = charge.Description,
                    Metadata = new Dictionary<string, string>(charge.Metadata),
                },
                new RequestOptions { IdempotencyKey = charge.RenewalOf is null ? charge.IdempotencyKey : RenewalKey(charge) },
                ct);

            return new StripeChargeOutcome(
                intent.Status == "succeeded", intent.Id,
                intent.Status == "succeeded" ? null : intent.Status);
        }
        catch (StripeException ex) when (ex.StripeError?.PaymentIntent is { } failed)
        {
            // A decline arrives as an exception that still carries the intent. The intent id is
            // kept so the failure can be found in the dashboard by reference.
            return new StripeChargeOutcome(false, failed.Id, ex.StripeError.Code ?? ex.Message);
        }
    }

    public StripeCompletedCheckout? ParseCompletedCheckout(string payload, string signatureHeader)
    {
        // Throws on a bad signature — deliberately not caught here. Verification failing is the
        // one case where nothing downstream may run.
        // throwOnApiVersionMismatch: false — the signature is the security boundary; the API
        // version is a compatibility hint, and refusing a genuine, signed event because Stripe
        // shipped a minor version bump would silently stop fulfilling real payments.
        var stripeEvent = EventUtility.ConstructEvent(
            payload, signatureHeader, _options.WebhookSecret, throwOnApiVersionMismatch: false);

        // A renewal's payment intent succeeds with no checkout session anywhere — the charge WAS
        // the whole interaction. Reduced to the same shape: the intent id serves as both session
        // and payment reference, and fulfillment's idempotency-by-reference makes the overlap
        // with checkout.session.completed (both fire for a checkout payment, in either order)
        // harmless rather than double-billed.
        if (stripeEvent.Type == "payment_intent.succeeded"
            && stripeEvent.Data.Object is PaymentIntent renewal)
        {
            return new StripeCompletedCheckout(
                renewal.Id, renewal.Id, renewal.CustomerId, renewal.PaymentMethodId,
                renewal.Metadata ?? new Dictionary<string, string>(),
                ChargeRef: renewal.LatestChargeId, AmountReceivedCents: renewal.AmountReceived);
        }

        if (stripeEvent.Type != "checkout.session.completed") return null;
        if (stripeEvent.Data.Object is not Session session) return null;

        // The session payload carries ids, not expanded objects. The payment method ref rides in
        // for the renewal job; fetched here, while we hold a verified event, not later on trust.
        string? paymentMethodRef = null;
        if (_client is not null && !string.IsNullOrEmpty(session.PaymentIntentId))
        {
            var intent = new PaymentIntentService(_client).Get(session.PaymentIntentId);
            paymentMethodRef = intent.PaymentMethodId;
        }

        return new StripeCompletedCheckout(
            session.Id, session.PaymentIntentId, session.CustomerId, paymentMethodRef,
            session.Metadata ?? new Dictionary<string, string>());
    }
}
