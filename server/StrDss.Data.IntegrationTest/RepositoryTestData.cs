using Microsoft.EntityFrameworkCore;
using Npgsql;
using StrDss.Common;
using StrDss.Data.Entities;

namespace StrDss.Data.IntegrationTest;

/// <summary>
/// Builds the minimum scenario rows needed by repository tests that exercise write paths or
/// state-dependent reads. Every row uses a unique code or number so tests are independent of the
/// initialization baseline, and every test runs in its own cloned database.
/// Each method only adds the entity to the context; callers decide when to call SaveChanges().
/// </summary>
internal static class RepositoryTestData
{
    public static string Unique(string prefix, int maxLength = 25)
    {
        var value = $"{prefix}{Guid.NewGuid():N}";
        return value.Length > maxLength ? value[..maxLength] : value;
    }

    public static DssOrganization AddOrganization(DssDbContext context, string organizationType, string? code = null)
    {
        code ??= Unique("T");
        var organization = new DssOrganization
        {
            OrganizationType = organizationType,
            OrganizationCd = code,
            OrganizationNm = $"{code} name"
        };
        context.DssOrganizations.Add(organization);
        return organization;
    }

    /// <summary>
    /// Moves a table's identity sequence past the highest existing key. A data-only export can leave a
    /// sequence behind rows that were inserted with explicit keys, which makes the next insert collide.
    /// </summary>
    public static async Task ResyncIdentitySequenceAsync(DssDbContext context, string table, string column)
    {
        using var commandBuilder = new NpgsqlCommandBuilder();
        var quotedTable = commandBuilder.QuoteIdentifier(table);
        var quotedColumn = commandBuilder.QuoteIdentifier(column);

        // Escape braces in identifiers because EF formats the raw SQL to substitute parameters.
        var sqlTable = quotedTable.Replace("{", "{{").Replace("}", "}}");
        var sqlColumn = quotedColumn.Replace("{", "{{").Replace("}", "}}");
        var sql = $"SELECT setval(pg_get_serial_sequence({{0}}, {{1}}), COALESCE((SELECT MAX({sqlColumn}) FROM {sqlTable}), 0) + 1, false)";

#pragma warning disable EF1002 // Identifiers are quoted; sequence lookup values are parameters.
        await context.Database.ExecuteSqlRawAsync(sql, quotedTable, column);
#pragma warning restore EF1002
    }

    public static async Task<DssUserIdentity> AddUserAsync(
        DssDbContext context, Guid? userGuid = null, DssOrganization? organization = null)
    {
        await ResyncIdentitySequenceAsync(context, "dss_user_identity", "user_identity_id");
        return AddUser(context, userGuid, organization);
    }

    private static DssUserIdentity AddUser(DssDbContext context, Guid? userGuid, DssOrganization? organization)
    {
        var user = new DssUserIdentity
        {
            UserGuid = userGuid ?? Guid.NewGuid(),
            DisplayNm = Unique("user_", 50),
            IdentityProviderNm = "idir",
            IsEnabled = true,
            AccessRequestStatusCd = "Approved",
            GivenNm = "Given",
            FamilyNm = "Family",
            RepresentedByOrganization = organization
        };
        context.DssUserIdentities.Add(user);
        return user;
    }

    public static DssRentalListingReport AddReport(
        DssDbContext context, DssOrganization platform, DateOnly periodYm, bool isCurrent = true)
    {
        var report = new DssRentalListingReport
        {
            ProvidingOrganization = platform,
            ReportPeriodYm = periodYm,
            IsCurrent = isCurrent
        };
        context.DssRentalListingReports.Add(report);
        return report;
    }

    /// <summary>
    /// Adds a listing. Pass a report to create a monthly snapshot row, or leave it null for a master row.
    /// </summary>
    public static DssRentalListing AddListing(
        DssDbContext context,
        DssOrganization platform,
        string? listingNo = null,
        DssRentalListingReport? report = null,
        DssRentalListing? derivedFrom = null,
        DssPhysicalAddress? address = null,
        short nightsBooked = 0,
        short separateReservations = 0)
    {
        var listing = new DssRentalListing
        {
            PlatformListingNo = listingNo ?? Unique("L", 50),
            OfferingOrganization = platform,
            IncludingRentalListingReport = report,
            DerivedFromRentalListing = derivedFrom,
            LocatingPhysicalAddress = address,
            NightsBookedQty = nightsBooked,
            SeparateReservationsQty = separateReservations,
            IsCurrent = true
        };
        context.DssRentalListings.Add(listing);
        return listing;
    }

    public static DssPhysicalAddress AddAddress(
        DssDbContext context, string? address = null, short? matchScore = null)
    {
        var physicalAddress = new DssPhysicalAddress
        {
            OriginalAddressTxt = address ?? $"{Unique("A", 40)} Test St, Victoria, BC",
            MatchScoreAmt = matchScore
        };
        context.DssPhysicalAddresses.Add(physicalAddress);
        return physicalAddress;
    }

    public static DssUploadDelivery AddUploadDelivery(
        DssDbContext context,
        DssOrganization platform,
        string uploadDeliveryType = UploadDeliveryTypes.ListingData,
        DateOnly? periodYm = null,
        string? hash = null,
        Guid? uploadUserGuid = null,
        string uploadStatus = UploadStatus.Pending,
        string registrationStatus = UploadStatus.NotApplicable)
    {
        var upload = new DssUploadDelivery
        {
            UploadDeliveryType = uploadDeliveryType,
            ReportPeriodYm = periodYm,
            SourceHashDsc = hash ?? Unique("hash", 64),
            ProvidingOrganization = platform,
            UploadStatus = uploadStatus,
            RegistrationStatus = registrationStatus,
            UploadUserGuid = uploadUserGuid,
            UploadDate = DateTime.UtcNow
        };
        context.DssUploadDeliveries.Add(upload);
        return upload;
    }

    public static DssUploadLine AddUploadLine(
        DssDbContext context,
        DssUploadDelivery upload,
        string orgCd,
        string recordNo,
        bool isProcessed = false,
        bool isValidationFailure = false,
        bool isSystemFailure = false,
        string? errorText = null)
    {
        var line = new DssUploadLine
        {
            IncludingUploadDelivery = upload,
            SourceOrganizationCd = orgCd,
            SourceRecordNo = recordNo,
            SourceLineTxt = $"{orgCd},{recordNo}",
            IsProcessed = isProcessed,
            IsValidationFailure = isValidationFailure,
            IsSystemFailure = isSystemFailure,
            ErrorTxt = errorText
        };
        context.DssUploadLines.Add(line);
        return line;
    }
}
