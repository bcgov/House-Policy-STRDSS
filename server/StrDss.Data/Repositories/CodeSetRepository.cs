using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using StrDss.Common;
using StrDss.Data.Entities;
using StrDss.Model;
using StrDss.Model.CommonCode;

namespace StrDss.Data.Repositories
{
    public interface ICodeSetRepository
    {
        Task<List<CommonCodeDto>> LoadCodeSetAsync(CancellationToken cancellationToken);
    }
    internal class CodeSetRepository : RepositoryBase<DssUserIdentity>, ICodeSetRepository
    {
        public CodeSetRepository(DssDbContext dbContext, ICurrentUser currentUser, ILogger<StrDssLogger> logger) 
            : base(dbContext, currentUser, logger)
        {
        }

        public async Task<List<CommonCodeDto>> LoadCodeSetAsync(CancellationToken cancellationToken)
        {
            var commonCodes = new List<CommonCodeDto>();

            commonCodes.AddRange(await
                _dbContext.DssBusinessLicenceStatusTypes
                .Select(x => new CommonCodeDto
                {
                    CodeSet = CodeSet.LicenceStatus,
                    CodeName = x.LicenceStatusType,
                    CodeValue = x.LicenceStatusTypeNm
                }).ToListAsync(cancellationToken)
            );

            commonCodes.AddRange(await
                _dbContext.DssPlatformTypes
                .Select(x => new CommonCodeDto
                {
                    CodeSet = CodeSet.PlatformTypes,
                    CodeName = x.PlatformType,
                    CodeValue = x.PlatformTypeNm
                }).ToListAsync(cancellationToken)
            );


            commonCodes.AddRange(await
                _dbContext.DssLocalGovernmentTypes
                .Select(x => new CommonCodeDto
                {
                    CodeSet = CodeSet.LocalGovTypes,
                    CodeName = x.LocalGovernmentType,
                    CodeValue = x.LocalGovernmentTypeNm
                }).ToListAsync(cancellationToken)
            );

            commonCodes.AddRange(await
                _dbContext.DssEconomicRegions
                .Select(x => new CommonCodeDto
                {
                    CodeSet = CodeSet.EconomicRegions,
                    CodeName = x.EconomicRegionDsc,
                    CodeValue = x.EconomicRegionNm
                }).ToListAsync(cancellationToken)
            );

            return commonCodes;
        }
    }
}
