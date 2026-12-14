using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using CustomerService.Domain.Common;
using CustomerService.Domain.Customers;

namespace CustomerService.Infrastructure.Persistence.Outbox;

/// <summary>
/// The published form of a domain event (contract version <see cref="SchemaVersion"/>):
/// <code>
/// { "eventId": "...", "eventType": "CustomerRegistered", "schemaVersion": 1,
///   "occurredAt": "2026-12-14T10:00:00Z", "tenantId": "...",
///   "data": { "customerId": "...", "customerNumber": "CUS-00000001", "customerType": "Individual", ... } }
/// </code>
/// <c>data</c> holds the event's own fields: ids, enum names (as strings) and changed field names.
/// Free-text reasons are left out (they may contain personal details); they are kept in the audit trail only.
/// </summary>
internal static class EventEnvelope
{
    public const int SchemaVersion = 1;

    private static readonly HashSet<string> EnvelopeFields = ["eventId", "occurredOnUtc", "tenantId"];

    private static readonly HashSet<string> FreeTextFields = ["reason", "changeReason", "deactivationReason", "reactivationReason"];

    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters =
        {
            new JsonStringEnumConverter(),
            new ValueJsonConverter<CustomerId, Guid>(id => id.Value, value => new CustomerId(value)),
            new ValueJsonConverter<AddressId, Guid>(id => id.Value, value => new AddressId(value)),
            new ValueJsonConverter<ContactId, Guid>(id => id.Value, value => new ContactId(value)),
            new ValueJsonConverter<IdentificationId, Guid>(id => id.Value, value => new IdentificationId(value)),
            new ValueJsonConverter<CustomerNumber, string>(number => number.Value, CustomerNumber.Create),
        },
    };

    /// <summary><c>CustomerRegisteredDomainEvent</c> → <c>CustomerRegistered</c>.</summary>
    public static string EventType(IDomainEvent domainEvent)
    {
        const string suffix = "DomainEvent";
        var name = domainEvent.GetType().Name;
        return name.EndsWith(suffix, StringComparison.Ordinal) ? name[..^suffix.Length] : name;
    }

    /// <summary>The event's own fields, without envelope fields and free-text reasons.</summary>
    public static JsonObject Data(IDomainEvent domainEvent)
    {
        var data = JsonSerializer.SerializeToNode(domainEvent, domainEvent.GetType(), JsonOptions)!.AsObject();

        foreach (var key in data.Select(p => p.Key).ToList())
        {
            if (EnvelopeFields.Contains(key) || FreeTextFields.Contains(key))
            {
                data.Remove(key);
            }
        }

        return data;
    }

    public static string Serialize(IDomainEvent domainEvent, Guid? tenantId) =>
        new JsonObject
        {
            ["eventId"] = domainEvent.EventId,
            ["eventType"] = EventType(domainEvent),
            ["schemaVersion"] = SchemaVersion,
            ["occurredAt"] = domainEvent.OccurredOnUtc,
            ["tenantId"] = tenantId,
            ["data"] = Data(domainEvent),
        }.ToJsonString(JsonOptions);

    /// <summary>Writes a single-value type (strongly-typed id, value object) as its bare value.</summary>
    private sealed class ValueJsonConverter<T, TValue>(Func<T, TValue> toValue, Func<TValue, T> fromValue) : JsonConverter<T>
    {
        public override T Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            fromValue(JsonSerializer.Deserialize<TValue>(ref reader, options)!);

        public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options) =>
            JsonSerializer.Serialize(writer, toValue(value), options);
    }
}
