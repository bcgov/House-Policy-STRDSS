using Microsoft.Extensions.Logging;
using StrDss.Common;
using StrDss.Service.HttpClients;
using Microsoft.Extensions.Configuration;
using StrDss.Data.Repositories;
using StrDss.Data.Entities;
using NetTopologySuite.Geometries;
using System.Text.RegularExpressions;
using System.Text.Json;
using System.Net;
using Refit;

namespace StrDss.Service;

public interface IPermitValidationService
{
    Task<(bool isValid, string registrationText)> ValidateRegistrationPermitAsync(string regNo, string unitNumber, string streetNumber, string postalCode);
    Task<(bool isStraaExempt, string registrationText)> CheckStraaExemptionStatus(string rentalAddress);
}

internal class PermitValidationService : IPermitValidationService
{
    private readonly IRegistrationApiClient _regApiClient;
    private readonly IGeocoderService _geocoder;
    private readonly IOrganizationRepository _orgRepo;
    private readonly IConfiguration _config;
    private readonly ILogger<StrDssLogger> _logger;
    private readonly string? _apiAccount;

    public PermitValidationService(IRegistrationApiClient regApiClient, IGeocoderService geocoder, IOrganizationRepository orgRepo,  IConfiguration config, ILogger<StrDssLogger> logger)
    {
        _regApiClient = regApiClient;
        _geocoder = geocoder;
        _orgRepo = orgRepo;
        _config = config;
        _logger = logger;
        _apiAccount = _config.GetValue<string>("REGISTRATION_API_ACCOUNT");
    }

    public async Task<(bool isValid, string registrationText)> ValidateRegistrationPermitAsync(string regNo, string unitNumber, string streetNumber, string postalCode)
    {
        var body = new Body
        {
            Identifier = regNo,
            Address = new()
            {
                UnitNumber = unitNumber,
                StreetNumber = streetNumber,
                PostalCode = postalCode
            }
        };

        try
        {
            _logger.LogInformation("Calling validate permit.");
            var response = await _regApiClient.ValidatePermit(body, _apiAccount ?? string.Empty);

            var errors = response.Errors ?? Array.Empty<Errors>();
            if (string.IsNullOrEmpty(response.Status))
            {
                if (errors.Count == 0)
                {
                    return (false, RegistrationValidationText.StatusNotFound);
                }

                _logger.LogInformation("Validate permit returned an error.");
                var errorDetails = errors.Select(error => $"{error.Code}:{error.Message}");
                return (false, string.Join("\n", errorDetails));
            }

            _logger.LogInformation("Permit status is: {PermitStatus}.", response.Status);
            var isValid = string.Equals(response.Status, "ACTIVE", StringComparison.OrdinalIgnoreCase);
            return (isValid, $"200:{response.Status}");
        }
        catch (ApiException ex) when (ex.StatusCode == HttpStatusCode.BadRequest)
        {
            _logger.LogError("Validate permit call returned {StatusCode}.", (int)ex.StatusCode);
            var errorMessage = ExtractBadRequestMessage(ex.Content);
            return (false, $"{(int)ex.StatusCode}:{errorMessage}");
        }
        catch (ApiException ex)
        {
            var statusCode = (int)ex.StatusCode;
            var message = statusCode switch
            {
                401 => RegistrationValidationText.ValidationException401,
                404 => RegistrationValidationText.ValidationException404,
                _ => RegistrationValidationText.ValidationException
            };

            _logger.LogError("Validate permit call returned {StatusCode}: {Message}", statusCode, ex.Message);
            return (false, $"{statusCode}:{message}");
        }
        catch (Exception ex)
        {
            _logger.LogError("Validate permit call threw an exception: {Message}", ex.Message);
            return (false, RegistrationValidationText.ValidationException);
        }
    }

    private static string ExtractBadRequestMessage(string? content)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            return "Unknown error.";
        }

        try
        {
            using var document = JsonDocument.Parse(content);
            if (!document.RootElement.TryGetProperty("rootCause", out var rootCauseElement)
                || rootCauseElement.ValueKind != JsonValueKind.String)
            {
                return "Unknown error.";
            }

            var rootCause = rootCauseElement.GetString();
            if (string.IsNullOrEmpty(rootCause))
            {
                return "Unknown error.";
            }

            var matches = Regex.Matches(rootCause, @"message:(?<message>[^,]+)");
            if (matches.Count == 0)
            {
                return "Unknown error in rootCause.";
            }

            var errorMessages = matches.Select(match => match.Groups["message"].Value.TrimEnd(']').Trim());
            return string.Join(" ", errorMessages);
        }
        catch (JsonException)
        {
            return "Unknown error.";
        }
    }

    public async Task<(bool isStraaExempt, string registrationText)> CheckStraaExemptionStatus(string rentalAddress)
    {
        bool isExempt = true;
        string registrationText = RegistrationValidationText.STRAAExempt;

        DssPhysicalAddress newAddress = new()
        {
            OriginalAddressTxt = rentalAddress
        };

        try
        {
            var geoError = await _geocoder.GetAddressAsync(newAddress, true);
            if (!string.IsNullOrEmpty(geoError))
            {
                _logger.LogError($"Geocoder error: {geoError}");
                 registrationText = RegistrationValidationText.AddressNotFound;
                isExempt = false;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError($"Geocoder Api threw an undhandled exception: {ex.Message}");
            registrationText = RegistrationValidationText.AddressNotFound;
            isExempt = false;
        }

        if (isExempt && newAddress.LocationGeometry is not null && newAddress.LocationGeometry is Point point)
        {
            var containingOrganizationId = await _orgRepo.GetContainingOrganizationIdAsync(point);
            if (containingOrganizationId == null)
            {
                _logger.LogError("Could not determine containing jurisdiction from rental address.");
                registrationText = RegistrationValidationText.JurisdictionNotFound;
                isExempt = false;
            }
            else
            {
                var org = await _orgRepo.GetOrganizationByIdAsync(containingOrganizationId.Value, CancellationToken.None);
                if (org == null || org.IsStraaExempt == null)
                {
                    _logger.LogError("Could not determine straaExempt status from the containing jurisdiction.");
                    registrationText = RegistrationValidationText.ExemptionStatusNotFound;
                    isExempt = false;
                }

                if (org.IsStraaExempt == false)
                {
                    _logger.LogError("Organization is not exempt from STRAA.");
                    registrationText = RegistrationValidationText.NotSTRAAExempt;
                    isExempt = false;
                }
            }
        }

        return (isExempt, registrationText);
    }
}
