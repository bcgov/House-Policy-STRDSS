using Refit;

namespace StrDss.Service.HttpClients
{
    /// <summary>
    /// Refit client for the BC Address Geocoder. Returns the raw GeoJSON so callers can keep the original
    /// response (e.g. <c>MatchResultJson</c>); see <see cref="IGeocoderService"/> for the mapping logic.
    /// </summary>
    public interface IGeocoderApi
    {
        [Get("/addresses.geojson")]
        Task<string> GetAddressesAsync(string addressString, int? maxResults = null, CancellationToken cancellationToken = default);
    }
}
