using System.Text.RegularExpressions;
using ObentoTensho.Contracts.Dtos.Delivery;
using ObentoTensho.Contracts.Errors;
using ObentoTensho.Core.Common;
using ObentoTensho.Core.Delivery.Abstractions;
using ObentoTensho.Core.Settings.Abstractions;
using ObentoTensho.Core.Settings.Domain;

namespace ObentoTensho.Core.Delivery.Services;

// Gợi ý địa chỉ giao hàng đi qua máy chủ: trình duyệt không gọi thẳng dịch vụ bản đồ (nhà mạng trong nước chặn Photon),
// khóa Google chỉ nằm ở máy chủ. Có khóa thì Google Places, chưa có thì Photon (OpenStreetMap)
public sealed partial class AddressSearchService(IAddressSearch search, ISettingsReader settings)
{
    public const int QueryMinLength = 3;
    public const int QueryMaxLength = 200;

    public async Task<Result<IReadOnlyList<AddressSuggestionDto>>> SuggestAsync(AddressSuggestRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!settings.GetBool(SettingKeys.DeliveryEnabled))
        {
            return Result.Failure<IReadOnlyList<AddressSuggestionDto>>(ErrorCodes.DeliveryDisabled);
        }

        var query = request.Query?.Trim() ?? string.Empty;
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (query.Length is < QueryMinLength or > QueryMaxLength || query.IndexOfAny(['<', '>']) >= 0)
        {
            errors["query"] = [query.Length > QueryMaxLength ? FieldErrorCodes.TooLong : FieldErrorCodes.InvalidFormat];
        }

        if (!ValidSession(request.SessionToken))
        {
            errors["sessionToken"] = [FieldErrorCodes.InvalidFormat];
        }

        if (errors.Count > 0)
        {
            return Result.Failure<IReadOnlyList<AddressSuggestionDto>>(ErrorCodes.ValidationFailed, errors);
        }

        var near = settings.Get(SettingKeys.DeliveryOrigin);
        return await search.SuggestAsync(query, near, request.SessionToken, cancellationToken) is { } list
            ? Result.Success(list)
            : Result.Failure<IReadOnlyList<AddressSuggestionDto>>(ErrorCodes.DeliveryUnavailable);
    }

    public async Task<Result<AddressSuggestionDto>> PlaceAsync(AddressPlaceRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!settings.GetBool(SettingKeys.DeliveryEnabled))
        {
            return Result.Failure<AddressSuggestionDto>(ErrorCodes.DeliveryDisabled);
        }

        if (request.PlaceId is null || !PlaceIdPattern().IsMatch(request.PlaceId) || !ValidSession(request.SessionToken))
        {
            return Result.Failure<AddressSuggestionDto>(ErrorCodes.ValidationFailed, new Dictionary<string, string[]>(StringComparer.Ordinal) { ["placeId"] = [FieldErrorCodes.InvalidFormat] });
        }

        return await search.PlaceAsync(request.PlaceId, request.SessionToken, cancellationToken) is { } place
            ? Result.Success(place)
            : Result.Failure<AddressSuggestionDto>(ErrorCodes.AddressNotFound);
    }

    private static bool ValidSession(string? token) => token is null || SessionPattern().IsMatch(token);

    [GeneratedRegex("^[A-Za-z0-9_-]{1,300}$", RegexOptions.None, 100)]
    private static partial Regex PlaceIdPattern();

    [GeneratedRegex("^[A-Za-z0-9-]{8,64}$", RegexOptions.None, 100)]
    private static partial Regex SessionPattern();
}
