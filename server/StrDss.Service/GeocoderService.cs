using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using NetTopologySuite.Geometries;
using StrDss.Common;
using StrDss.Data.Entities;
using StrDss.Model;
using Refit;
using StrDss.Service.HttpClients;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace StrDss.Service;

public interface IGeocoderService
{
    Task<string> GetAddressAsync(DssPhysicalAddress addressText, bool bCheckThreshold = false, CancellationToken cancellationToken = default);
    Task<List<AddressDto>> GetAddressCandidatesAsync(string addressText, int maxResults, CancellationToken cancellationToken = default);
}

internal class GeocoderService : IGeocoderService
{
    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals
    };

    private readonly IGeocoderApi _geocoderApi;
    private readonly IConfiguration _config;
    private readonly ILogger<StrDssLogger> _logger;

    public GeocoderService(IGeocoderApi geocoderApi, IConfiguration config, ILogger<StrDssLogger> logger)
    {
        _geocoderApi = geocoderApi;
        _config = config;
        _logger = logger;
    }

    public async Task<string> GetAddressAsync(DssPhysicalAddress address, bool bCheckThreshold = false, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation($"[Egress] Calling Geocoder API: {_config.GetValue<string>("GEOCODER_URL")}");

        try
        {
            var response = await _geocoderApi.GetAddressesAsync(SanitizeAddress(address.OriginalAddressTxt), cancellationToken: cancellationToken);

            address.MatchResultJson = response;

            var root = JsonSerializer.Deserialize<GeocoderResponse>(response, _jsonOptions);

            if (root?.Features != null && root.Features.Length > 0)
            {
                var feature = root.Features[0];
                var properties = feature.Properties;

                address.MatchAddressTxt = properties.FullAddress;
                address.MatchScoreAmt = (short)properties.Score;
                address.UnitNo = properties.UnitNumber;
                address.CivicNo = properties.CivicNumber.ToString();
                address.StreetNm = properties.StreetName;
                address.StreetTypeDsc = properties.StreetType;
                address.StreetDirectionDsc = properties.StreetDirection;
                address.LocalityNm = properties.LocalityName;
                address.LocalityTypeDsc = properties.LocalityType;
                address.ProvinceCd = properties.ProvinceCode;
                address.SiteNo = properties.SiteId;
                address.BlockNo = properties.BlockId;
                address.LocationGeometry = new Point(feature.Geometry.Coordinates[0], feature.Geometry.Coordinates[1]) { SRID = 4326 };
                address.IsSystemProcessing = true;
                address.IsExempt = false;
                address.IsMatchCorrected = false;
                address.IsMatchVerified = false;
            }

            return bCheckThreshold ? address.MatchScoreAmt < _config.GetValue<int>("GEOCODER_MATCH_SCORE_THRESHOLD") ? "No address found, Geocoder match score: " + address.MatchScoreAmt : "" : "";
        }
        catch (ApiException ex)
        {
            // Refit surfaces non-success responses as ApiException; the response body (if any) explains the failure.
            address.MatchScoreAmt = 0;
            _logger.LogError(ex, "Geocoder API returned {StatusCode} for address '{Address}': {Content}",
                (int)ex.StatusCode, address.OriginalAddressTxt, ex.Content);
            return $"Geocoder API error {(int)ex.StatusCode} ({ex.StatusCode})";
        }
        catch (JsonException ex)
        {
            address.MatchScoreAmt = 0;
            _logger.LogError(ex, "Unable to parse the Geocoder API response for address '{Address}'", address.OriginalAddressTxt);
            return "Unable to parse the Geocoder API response";
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            // Network failure or the HttpClient timeout elapsing.
            address.MatchScoreAmt = 0;
            _logger.LogError(ex, "Geocoder API request failed for address '{Address}'", address.OriginalAddressTxt);
            return $"Geocoder API request failed: {ex.Message}";
        }
        catch (Exception ex)
        {
            // Callers rely on an error string rather than an exception (e.g. batch address cleanup), so keep a catch-all.
            address.MatchScoreAmt = 0;
            _logger.LogError(ex, "Unexpected error geocoding address '{Address}'", address.OriginalAddressTxt);
            return ex.Message;
        }
    }

    public async Task<List<AddressDto>> GetAddressCandidatesAsync(string addressText, int maxResults, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation($"[Egress] Calling Geocoder API: {_config.GetValue<string>("GEOCODER_URL")}");

        var addresses = new List<AddressDto>();

        var response = await _geocoderApi.GetAddressesAsync(SanitizeAddress(addressText), maxResults, cancellationToken);

        var root = JsonSerializer.Deserialize<GeocoderResponse>(response, _jsonOptions);

        if (root?.Features != null && root.Features.Length > 0)
        {
            foreach (var feature in root.Features)
            {
                addresses.Add(new AddressDto
                {
                    LocationGeometry = new Point(feature.Geometry.Coordinates[0], feature.Geometry.Coordinates[1]) { SRID = 4326 },
                    Address = feature.Properties.FullAddress,
                    Score = feature.Properties.Score,
                });
            }
        }

        return addresses;
    }

    private static string SanitizeAddress(string address)
    {
        var toRemove = ", Canada";

        address = address.Replace("#", " UNIT ");

        if (address.EndsWith(toRemove))
        {
            address = address[..^toRemove.Length];
        }

        return address;
    }
}
