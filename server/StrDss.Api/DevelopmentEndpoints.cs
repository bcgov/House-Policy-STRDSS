using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NetTopologySuite.Geometries;
using StrDss.Data.Entities;
using StrDss.Data.Repositories;
using StrDss.Service;

namespace StrDss.Api
{
    /// <summary>
    /// Minimal API endpoints for diagnosing the geocoder and jurisdiction lookup.
    /// These are anonymous, so they must only be mapped when running in the Development environment.
    /// </summary>
    public static class DevelopmentEndpoints
    {
        public static IEndpointRouteBuilder MapDevelopmentEndpoints(this IEndpointRouteBuilder endpoints)
        {
            var group = endpoints.MapGroup("/api/dev")
                .WithTags("Development")
                .AllowAnonymous();

            group.MapGet("/geocoder", TestGeocoderAsync);
            group.MapGet("/jurisdiction", GetJurisdictionInfoAsync);

            return endpoints;
        }

        private static async Task<IResult> TestGeocoderAsync(
            [FromQuery] string? address,
            IGeocoderService geocoder,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(address))
                return Results.BadRequest(new { error = "Address query parameter is required." });

            try
            {
                var physicalAddress = new DssPhysicalAddress
                {
                    OriginalAddressTxt = address
                };

                var error = await geocoder.GetAddressAsync(physicalAddress, cancellationToken: cancellationToken);

                return Results.Ok(new
                {
                    success = string.IsNullOrEmpty(error),
                    error,
                    originalAddress = physicalAddress.OriginalAddressTxt,
                    matchedAddress = physicalAddress.MatchAddressTxt,
                    matchScore = physicalAddress.MatchScoreAmt,
                    siteNo = physicalAddress.SiteNo,
                    civicNo = physicalAddress.CivicNo,
                    streetName = physicalAddress.StreetNm,
                    locality = physicalAddress.LocalityNm,
                    province = physicalAddress.ProvinceCd,
                    containingOrganizationId = physicalAddress.ContainingOrganizationId,
                    hasLocationGeometry = physicalAddress.LocationGeometry != null
                });
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                return Results.Ok(new
                {
                    success = false,
                    error = $"Exception occurred: {ex.Message}"
                });
            }
        }

        private static async Task<IResult> GetJurisdictionInfoAsync(
            [FromQuery] string? address,
            IGeocoderService geocoder,
            IOrganizationRepository orgRepo,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(address))
                return Results.BadRequest(new { error = "Address query parameter is required." });

            try
            {
                // First, geocode the address
                var physicalAddress = new DssPhysicalAddress
                {
                    OriginalAddressTxt = address
                };

                var geocoderError = await geocoder.GetAddressAsync(physicalAddress, cancellationToken: cancellationToken);

                if (!string.IsNullOrEmpty(geocoderError))
                {
                    return Results.Ok(new
                    {
                        success = false,
                        error = $"Geocoder error: {geocoderError}",
                        originalAddress = address
                    });
                }

                if (physicalAddress.LocationGeometry is not Point point)
                {
                    return Results.Ok(new
                    {
                        success = false,
                        error = "No valid location geometry found for the address",
                        originalAddress = address,
                        matchedAddress = physicalAddress.MatchAddressTxt
                    });
                }

                // Look up the containing organization
                var containingOrganizationId = await orgRepo.GetContainingOrganizationIdAsync(point, cancellationToken);

                if (containingOrganizationId == null)
                {
                    return Results.Ok(new
                    {
                        success = true,
                        originalAddress = address,
                        matchedAddress = physicalAddress.MatchAddressTxt,
                        locationFound = true,
                        jurisdictionFound = false,
                        message = "No containing jurisdiction found for this location"
                    });
                }

                // Get the organization details
                var organization = await orgRepo.GetOrganizationByIdAsync(containingOrganizationId.Value, cancellationToken);

                if (organization == null)
                {
                    return Results.Ok(new
                    {
                        success = true,
                        originalAddress = address,
                        matchedAddress = physicalAddress.MatchAddressTxt,
                        locationFound = true,
                        jurisdictionFound = false,
                        containingOrganizationId = containingOrganizationId.Value,
                        message = "Organization not found for the containing organization ID"
                    });
                }

                return Results.Ok(new
                {
                    success = true,
                    originalAddress = address,
                    matchedAddress = physicalAddress.MatchAddressTxt,
                    locationFound = true,
                    jurisdictionFound = true,
                    jurisdiction = new
                    {
                        organizationId = organization.OrganizationId,
                        organizationName = organization.OrganizationNm,
                        organizationType = organization.OrganizationType,
                        organizationCode = organization.OrganizationCd,
                        isStraaExempt = organization.IsStraaExempt
                    },
                    geocoderInfo = new
                    {
                        matchScore = physicalAddress.MatchScoreAmt,
                        siteNo = physicalAddress.SiteNo,
                        civicNo = physicalAddress.CivicNo,
                        streetName = physicalAddress.StreetNm,
                        locality = physicalAddress.LocalityNm,
                        province = physicalAddress.ProvinceCd
                    }
                });
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                return Results.Ok(new
                {
                    success = false,
                    error = $"Exception occurred: {ex.Message}",
                    originalAddress = address
                });
            }
        }
    }
}
