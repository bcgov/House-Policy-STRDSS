using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using NetTopologySuite.Geometries;
using StrDss.Common;
using StrDss.Data;
using StrDss.Data.Repositories;
using StrDss.Model;
using StrDss.Model.OrganizationDtos;

namespace StrDss.Service
{
    public interface IOrganizationService
    {
        Task<List<LocalGovTypeDto>> GetLocalGovTypesAsync(CancellationToken cancellationToken);
        Task<List<EconomicRegionDto>> GetEconomicRegionsAsync(CancellationToken cancellationToken);
        Task<List<OrganizationTypeDto>> GetOrganizationTypesAsync(CancellationToken cancellationToken);
        Task<List<OrganizationDto>> GetOrganizationsAsync(string? type, CancellationToken cancellationToken);
        Task<List<DropdownNumDto>> GetOrganizationsDropdownAsync(string? type, CancellationToken cancellationToken);
        Task<OrganizationDto?> GetOrganizationByIdAsync(long id, CancellationToken cancellationToken);
        Task<long?> GetContainingOrganizationIdAsync(Point point, CancellationToken cancellationToken = default);
        Task<StrRequirementsDto?> GetStrRequirementsAsync(double longitude, double latitude, CancellationToken cancellationToken);
        Task<PagedDto<PlatformViewDto>> GetPlatformsAsync(int pageSize, int pageNumber, string orderBy, string direction, CancellationToken cancellationToken);
        Task<PlatformViewDto?> GetPlatformAsync(long id, CancellationToken cancellationToken);
        Task<List<PlatformTypeDto>> GetPlatformTypesAsync(CancellationToken cancellationToken);
        Task<(Dictionary<string, List<string>>, long)> CreatePlatformAsync(PlatformCreateDto dto, CancellationToken cancellationToken);
        Task<Dictionary<string, List<string>>> UpdatePlatformAsync(PlatformUpdateDto dto, CancellationToken cancellationToken);
        Task<(Dictionary<string, List<string>>, long)> CreatePlatformSubAsync(PlatformSubCreateDto dto, CancellationToken cancellationToken);
        Task<Dictionary<string, List<string>>> UpdatePlatformSubAsync(PlatformSubUpdateDto dto, CancellationToken cancellationToken);
        Task<PagedDto<LocalGovViewDto>> GetLocalGovsAsync(int pageSize, int pageNumber, string orderBy, string direction, CancellationToken cancellationToken);
        Task<LocalGovViewDto?> GetLocalGovAsync(long id, CancellationToken cancellationToken);
        Task<Dictionary<string, List<string>>> UpdateLocalGovAsync(LocalGovUpdateDto dto, CancellationToken cancellationToken);
        Task<JurisdictionsViewDto?> GetJurisdictionAsync(long id, CancellationToken cancellationToken);
        Task<Dictionary<string, List<string>>> UpdateJurisdictionAsync(JurisdictionUpdateDto dto, CancellationToken cancellationToken);
    }
    internal class OrganizationService : ServiceBase, IOrganizationService
    {
        private IOrganizationRepository _orgRepo;
        private ICodeSetRepository _codeSetRepo;

        public OrganizationService(ICurrentUser currentUser, IFieldValidatorService validator, IUnitOfWork unitOfWork, IHttpContextAccessor httpContextAccessor, ILogger<StrDssLogger> logger,
            IOrganizationRepository orgRepo, ICodeSetRepository codeSetRep) 
            : base(currentUser, validator, unitOfWork, httpContextAccessor, logger)
        {
            _orgRepo = orgRepo;
            _codeSetRepo = codeSetRep;
        }
        public async Task<List<LocalGovTypeDto>> GetLocalGovTypesAsync(CancellationToken cancellationToken)
        {
            return await _orgRepo.GetLocalGovTypesAsync(cancellationToken);
        }
        public async Task<List<EconomicRegionDto>> GetEconomicRegionsAsync(CancellationToken cancellationToken)
        {
            return await _orgRepo.GetEconomicRegionsAsync(cancellationToken);
        }
        public async Task<List<OrganizationTypeDto>> GetOrganizationTypesAsync(CancellationToken cancellationToken)
        {
            return await _orgRepo.GetOrganizationTypesAsync(cancellationToken);
        }

        public async Task<List<OrganizationDto>> GetOrganizationsAsync(string? type, CancellationToken cancellationToken)
        {
            return await _orgRepo.GetOrganizationsAsync(type, cancellationToken);
        }

        public async Task<List<DropdownNumDto>> GetOrganizationsDropdownAsync(string? type, CancellationToken cancellationToken)
        {
            return await _orgRepo.GetOrganizationsAsync(type, x => new DropdownNumDto
            {
                Id = x.OrganizationId,
                Description = x.OrganizationNm,
                LocalGovernmentType = x.LocalGovernmentType,
            }, cancellationToken);
        }

        public async Task<OrganizationDto?> GetOrganizationByIdAsync(long id, CancellationToken cancellationToken)
        {
            return await _orgRepo.GetOrganizationByIdAsync(id, cancellationToken);
        }

        public async Task<long?> GetContainingOrganizationIdAsync(Point point, CancellationToken cancellationToken = default)
        {
            return await _orgRepo.GetContainingOrganizationIdAsync(point, cancellationToken);
        }

        public async Task<StrRequirementsDto?> GetStrRequirementsAsync(double longitude, double latitude, CancellationToken cancellationToken)
        {
            return await _orgRepo.GetStrRequirementsAsync(longitude, latitude, cancellationToken);
        }

        public async Task<PagedDto<PlatformViewDto>> GetPlatformsAsync(int pageSize, int pageNumber, string orderBy, string direction, CancellationToken cancellationToken)
        {
            return await _orgRepo.GetPlatformsAsync(pageSize, pageNumber, orderBy, direction, cancellationToken);
        }

        public async Task<PlatformViewDto?> GetPlatformAsync(long id, CancellationToken cancellationToken)
        {
            return await _orgRepo.GetPlatformAsync(id, cancellationToken);
        }

        public async Task<List<PlatformTypeDto>> GetPlatformTypesAsync(CancellationToken cancellationToken)
        {
            return await _orgRepo.GetPlatformTypesAsync(cancellationToken);
        }

        public async Task<(Dictionary<string, List<string>>, long)> CreatePlatformAsync(PlatformCreateDto dto, CancellationToken cancellationToken)
        {
            var errors = new Dictionary<string, List<string>>();

            await ValidatePlatformCreateDtoAsync<PlatformCreateDto>(dto, errors, cancellationToken);

            if (errors.Any())
            {
                return (errors, 0);
            }

            var entity = await _orgRepo.CreatePlatformAsync(dto, cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            return (errors, entity.OrganizationId);
        }

        private async Task<Dictionary<string, List<string>>> ValidatePlatformCreateDtoAsync<T>(IPlatformCreateDto dto, Dictionary<string, List<string>> errors, CancellationToken cancellationToken)
            where T : class, IPlatformCreateDto
        {
            if (!_validator.CommonCodes.Any())
            {
                _validator.CommonCodes = await _codeSetRepo.LoadCodeSetAsync(cancellationToken);
            }

            _validator.Validate(Entities.Platform, (T)dto, errors);

            if (errors.Any())
            {
                return errors;
            }

            if (await _orgRepo.DoesOrgCdExistAsync(dto.OrganizationCd, cancellationToken))
            {
                errors.AddItem("OrganizationCd", $"Organization Code {dto.OrganizationCd} already exists");
            }

            return errors;
        }

        public async Task<Dictionary<string, List<string>>> UpdatePlatformAsync(PlatformUpdateDto dto, CancellationToken cancellationToken)
        {
            var errors = new Dictionary<string, List<string>>();

            await ValidatePlatformUpdateDtoAsync<PlatformUpdateDto>(dto, errors, cancellationToken);

            if (errors.Any())
            {
                return errors;
            }

            await _orgRepo.UpdatePlatformAsync(dto, cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            return errors;
        }

        private async Task<Dictionary<string, List<string>>> ValidatePlatformUpdateDtoAsync<T>(IPlatformUpdateDto dto, Dictionary<string, List<string>> errors, CancellationToken cancellationToken)
            where T : class, IPlatformUpdateDto
        {
            var platformDto = await _orgRepo.GetPlatformAsync(dto.OrganizationId, cancellationToken);

            if (platformDto == null)
            {
                errors.AddItem("OrganizationId", $"Platform with ID {dto.OrganizationId} does not exist");
                return errors;
            }

            if (!_validator.CommonCodes.Any())
            {
                _validator.CommonCodes = await _codeSetRepo.LoadCodeSetAsync(cancellationToken);
            }

            _validator.Validate(Entities.Platform, (T)dto, errors);

            return errors;
        }

        public async Task<(Dictionary<string, List<string>>, long)> CreatePlatformSubAsync(PlatformSubCreateDto dto, CancellationToken cancellationToken)
        {
            var errors = new Dictionary<string, List<string>>();

            await ValidateParentPlatformAsync(errors, dto.ManagingOrganizationId, cancellationToken);

            if (errors.Any())
            {
                return (errors, 0);
            }

            await ValidatePlatformCreateDtoAsync<PlatformSubCreateDto>(dto, errors, cancellationToken);

            if (errors.Any())
            {
                return (errors, 0);
            }

            var entity = await _orgRepo.CreatePlatformSubAsync(dto, cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            return (errors, entity.OrganizationId);
        }

        private async Task<Dictionary<string, List<string>>> ValidateParentPlatformAsync(Dictionary<string, List<string>> errors, long parentPlatformId, CancellationToken cancellationToken)
        {
            var parentPlatform = await _orgRepo.GetOrganizationByIdAsync(parentPlatformId, cancellationToken);

            if (parentPlatform == null)
            {
                errors.AddItem("ManagingOrganizationId", $"No parent platform found with ID {parentPlatformId}.");
                return errors;
            }

            if (parentPlatform.OrganizationType != OrganizationTypes.Platform)
            {
                errors.AddItem("ManagingOrganizationId", $"The organization with ID {parentPlatformId} is not a platform (current type: {parentPlatform.OrganizationType}).");
            }

            if (parentPlatform.ManagingOrganizationId != null)
            {
                errors.AddItem("ManagingOrganizationId", $"The parent platform with ID {parentPlatformId} is a subsidiary and a subsidiary cannot be added to a subsidiary platform.");
            }

            return errors;
        }

        public async Task<Dictionary<string, List<string>>> UpdatePlatformSubAsync(PlatformSubUpdateDto dto, CancellationToken cancellationToken)
        {
            var errors = new Dictionary<string, List<string>>();

            await ValidateParentPlatformAsync(errors, dto.ManagingOrganizationId, cancellationToken);

            if (errors.Any())
            {
                return errors;
            }

            await ValidatePlatformUpdateDtoAsync<PlatformSubUpdateDto>(dto, errors, cancellationToken);

            if (errors.Any())
            {
                return errors;
            }

            await _orgRepo.UpdatePlatformSubAsync(dto, cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            return errors;
        }

        public async Task<PagedDto<LocalGovViewDto>> GetLocalGovsAsync(int pageSize, int pageNumber, string orderBy, string direction, CancellationToken cancellationToken)
        {
            return await _orgRepo.GetLocalGovsAsync(pageSize, pageNumber, orderBy, direction, cancellationToken);
        }
        public async Task<LocalGovViewDto?> GetLocalGovAsync(long id, CancellationToken cancellationToken)
        {
            return await _orgRepo.GetLocalGovAsync(id, cancellationToken);
        }

        public async Task<Dictionary<string, List<string>>> UpdateLocalGovAsync(LocalGovUpdateDto dto, CancellationToken cancellationToken)
        {
            var errors = new Dictionary<string, List<string>>();

            await ValidateLocalGovUpdateDtoAsync(dto, errors, cancellationToken);

            if (errors.Any())
            {
                return errors;
            }

            await _orgRepo.UpdateLocalGovAsync(dto, cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            return errors;
        }

        private async Task<Dictionary<string, List<string>>> ValidateLocalGovUpdateDtoAsync(LocalGovUpdateDto dto, Dictionary<string, List<string>> errors, CancellationToken cancellationToken)
        {
            var localGov = await _orgRepo.GetLocalGovAsync(dto.OrganizationId, cancellationToken);

            if (localGov == null)
            {
                errors.AddItem("OrganizationId", $"Local government with ID {dto.OrganizationId} does not exist");
                return errors;
            }

            if (!_validator.CommonCodes.Any())
            {
                _validator.CommonCodes = await _codeSetRepo.LoadCodeSetAsync(cancellationToken);
            }

            _validator.Validate(Entities.LocalGov, dto, errors);

            return errors;
        }

        public async Task<JurisdictionsViewDto?> GetJurisdictionAsync(long id, CancellationToken cancellationToken)
        {
            return await _orgRepo.GetJurisdictionAsync(id, cancellationToken);
        }

        public async Task<Dictionary<string, List<string>>> UpdateJurisdictionAsync(JurisdictionUpdateDto dto, CancellationToken cancellationToken)
        {
            var errors = new Dictionary<string, List<string>>();

            await ValidateJurisdictionUpdateDtoAsync(dto, errors, cancellationToken);

            if (errors.Any())
            {
                return errors;
            }

            await _orgRepo.UpdateJurisdictionAsync(dto, cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            return errors;
        }

        private async Task<Dictionary<string, List<string>>> ValidateJurisdictionUpdateDtoAsync(JurisdictionUpdateDto dto, Dictionary<string, List<string>> errors, CancellationToken cancellationToken)
        {
            var jurisdiction = await _orgRepo.GetJurisdictionAsync(dto.OrganizationId, cancellationToken);

            if (jurisdiction == null)
            {
                errors.AddItem("OrganizationId", $"Jurisdiction with ID {dto.OrganizationId} does not exist");
                return errors;
            }

            if (dto.ManagingOrganizationId == null)
            {
                errors.AddItem("ManagingOrganizationId", $"The local government name field is required.");
                return errors;
            }

            var localGov = await _orgRepo.GetLocalGovAsync(dto.ManagingOrganizationId.Value, cancellationToken);

            if (localGov == null)
            {
                errors.AddItem("ManagingOrganizationId", $"Local government with ID {dto.ManagingOrganizationId} does not exist");
                return errors;
            }

            if (!_validator.CommonCodes.Any())
            {
                _validator.CommonCodes = await _codeSetRepo.LoadCodeSetAsync(cancellationToken);
            }

            _validator.Validate(Entities.Jurisdiction, dto, errors);

            return errors;
        }
    }
}
