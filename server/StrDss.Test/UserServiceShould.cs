using Moq;
using StrDss.Data.Repositories;
using StrDss.Data;
using StrDss.Model.UserDtos;
using StrDss.Model;
using AutoFixture.Xunit2;
using StrDss.Service;
using Xunit;
using StrDss.Model.OrganizationDtos;
using StrDss.Common;

namespace StrDss.Test
{
    public class UserServiceShould
    {
        private const string UserNotFoundError = "User ({0}) doesn't exist";
        private const string OrgNotFoundError = "Organization ({0}) doesn't exist";
        private const string RoleNotFoundError = "Role ({0}) doesn't exist";

        [Theory]
        [AutoDomainData]
        public async Task CreateAccessRequestAsync_ValidDto_NoErrors(
            AccessRequestCreateDto dto,
            UserDto userDto,
            OrganizationDto organizationDto,
            [Frozen] Mock<IUserRepository> userRepoMock,
            [Frozen] Mock<ICurrentUser> currentUserMock,
            [Frozen] Mock<IUnitOfWork> unitOfWorkMock,
            [Frozen] Mock<IOrganizationRepository> organizationRepoMock,
            [Sut] IUserService sut)
        {
            // Arrange
            SetupCurrentUser(currentUserMock);
            SetupUserRepository(userRepoMock, null, userDto);
            SetupUnitOfWork(unitOfWorkMock);
            SetupOrganizationRepository(organizationRepoMock, organizationDto);

            // Act
            var result = await sut.CreateAccessRequestAsync(dto, CancellationToken.None);

            // Assert
            Assert.Empty(result);
            unitOfWorkMock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.AtLeastOnce);
        }

        [Theory]
        [AutoDomainData]
        public async Task ValidateAccessRequestCreateDtoAsync_AccessRequestPending_ReturnsError(
            AccessRequestCreateDto dto,
            UserDto userDto,
            [Frozen] Mock<IUserRepository> userRepoMock,
            [Sut] IUserService sut)
        {
            // Arrange
            userDto.AccessRequestStatusCd = AccessRequestStatuses.Requested;
            userRepoMock.Setup(x => x.GetUserByCurrentUserAsync(It.IsAny<CancellationToken>())).ReturnsAsync(userDto);

            // Act
            var errors = await sut.CreateAccessRequestAsync(dto, CancellationToken.None);

            // Assert
            Assert.Single(errors);
            Assert.True(errors.ContainsKey("entity"));
            Assert.Equal("Your access request is pending", errors["entity"].First());
        }

        [Theory]
        [AutoDomainData]
        public async Task ValidateAccessRequestCreateDtoAsync_AccessDisabled_ReturnsError(
            AccessRequestCreateDto dto,
            UserDto userDto,
            [Frozen] Mock<IUserRepository> userRepoMock,
            [Sut] IUserService sut)
        {
            // Arrange
            userDto.AccessRequestStatusCd = AccessRequestStatuses.Approved;
            userDto.IsEnabled = false;
            userRepoMock.Setup(x => x.GetUserByCurrentUserAsync(It.IsAny<CancellationToken>())).ReturnsAsync(userDto);

            // Act
            var errors = await sut.CreateAccessRequestAsync(dto, CancellationToken.None);

            // Assert
            Assert.Single(errors);
            Assert.True(errors.ContainsKey("entity"));
            Assert.Equal("Your access has been disabled", errors["entity"].First());
        }

        [Theory]
        [AutoDomainData]
        public async Task ValidateAccessRequestCreateDtoAsync_AccessAlreadyApproved_ReturnsError(
            AccessRequestCreateDto dto,
            UserDto userDto,
            [Frozen] Mock<IUserRepository> userRepoMock,
            [Sut] IUserService sut)
        {
            // Arrange
            userDto.AccessRequestStatusCd = AccessRequestStatuses.Approved;
            userRepoMock.Setup(x => x.GetUserByCurrentUserAsync(It.IsAny<CancellationToken>())).ReturnsAsync(userDto);

            // Act
            var errors = await sut.CreateAccessRequestAsync(dto, CancellationToken.None);

            // Assert
            Assert.Single(errors);
            Assert.True(errors.ContainsKey("entity"));
            Assert.Equal("Your access has been already approved", errors["entity"].First());
        }


        [Theory]
        [AutoDomainData]
        public async Task ValidateAccessRequestCreateDtoAsync_InvalidOrganizationType_ReturnsError(
            AccessRequestCreateDto dto,
            [Frozen] Mock<IOrganizationRepository> orgRepoMock,
            [Sut] IUserService sut)
        {
            // Arrange
            orgRepoMock.Setup(x => x.GetOrganizationTypesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new List<OrganizationTypeDto>());

            // Act
            var errors = await sut.CreateAccessRequestAsync(dto, CancellationToken.None);

            // Assert
            Assert.Single(errors);
            Assert.True(errors.ContainsKey("organizationType"));
            Assert.Equal("Organization type is not valid", errors["organizationType"].First());
        }

        [Theory]
        [AutoDomainData]
        public async Task ValidateAccessRequestCreateDtoAsync_EmptyOrganizationName_ReturnsError(
            AccessRequestCreateDto dto,
            OrganizationDto organizationDto,
            [Frozen] Mock<IOrganizationRepository> orgRepoMock,
            [Sut] IUserService sut)
        {
            // Arrange
            SetupOrganizationRepository(orgRepoMock, organizationDto);
            dto.OrganizationName = "";

            // Act
            var errors = await sut.CreateAccessRequestAsync(dto, CancellationToken.None);

            // Assert
            Assert.Single(errors);
            Assert.True(errors.ContainsKey("organizationName"));
            Assert.Equal("Organization name is mandatory", errors["organizationName"].First());
        }

        [Theory]
        [AutoDomainData]
        public async Task DenyAccessRequest_UserNotFound_ReturnsError(
            AccessRequestDenyDto dto,
            [Frozen] Mock<IUserRepository> userRepoMock,
            [Sut] IUserService sut)
        {
            // Arrange
            userRepoMock.Setup(x => x.GetUserByIdAsync(It.IsAny<long>(), It.IsAny<CancellationToken>())).ReturnsAsync((UserDto)null!);

            // Act
            var errors = await sut.DenyAccessRequestAsync(dto, CancellationToken.None);

            // Assert
            Assert.Single(errors);
            Assert.True(errors.ContainsKey("entity"));
            Assert.Equal($"Access request ({dto.UserIdentityId}) doesn't exist", errors["entity"].First());
        }

        [Theory]
        [AutoDomainData]
        public async Task DenyAccessRequest_RequestNotPending_ReturnsError(
            AccessRequestDenyDto dto,
            UserDto userDto,
            [Frozen] Mock<IUserRepository> userRepoMock,
            [Sut] IUserService sut)
        {
            // Arrange
            userDto.AccessRequestStatusCd = AccessRequestStatuses.Approved;
            userRepoMock.Setup(x => x.GetUserByIdAsync(It.IsAny<long>(), It.IsAny<CancellationToken>())).ReturnsAsync(userDto);

            // Act
            var errors = await sut.DenyAccessRequestAsync(dto, CancellationToken.None);

            // Assert
            Assert.Single(errors);
            Assert.True(errors.ContainsKey("entity"));
            Assert.Equal($"Unable to deny access request. The request is currently in status '{userDto.AccessRequestStatusCd}', which does not allow denial.", errors["entity"].First());
        }

        [Theory]
        [AutoDomainData]
        public async Task DenyAccessRequest_UserEmailEmpty_ReturnsError(
            AccessRequestDenyDto dto,
            UserDto userDto,
            [Frozen] Mock<IUserRepository> userRepoMock,
            [Sut] IUserService sut)
        {
            // Arrange
            userDto.EmailAddressDsc = "";
            userRepoMock.Setup(x => x.GetUserByIdAsync(It.IsAny<long>(), It.IsAny<CancellationToken>())).ReturnsAsync(userDto);

            // Act
            var errors = await sut.DenyAccessRequestAsync(dto, CancellationToken.None);

            // Assert
            Assert.Single(errors);
            Assert.True(errors.ContainsKey("entity"));
            Assert.Equal("The user doesn't have email address.", errors["entity"].First());
        }

        [Theory]
        [AutoDomainData]
        public async Task ApproveAccessRequest_UserNotFound_ReturnsError(
            AccessRequestApproveDto dto,
            [Frozen] Mock<IUserRepository> userRepoMock,
            [Sut] IUserService sut)
        {
            // Arrange
            userRepoMock.Setup(x => x.GetUserByIdAsync(It.IsAny<long>(), It.IsAny<CancellationToken>())).ReturnsAsync((UserDto)null!);

            // Act
            var errors = await sut.ApproveAccessRequestAsync(dto, CancellationToken.None);

            // Assert
            Assert.Single(errors);
            Assert.True(errors.ContainsKey("entity"));
            Assert.Equal($"Access request ({dto.UserIdentityId}) doesn't exist", errors["entity"].First());
        }

        [Theory]
        [AutoDomainData]
        public async Task ApproveAccessRequest_RequestNotPending_ReturnsError(
            AccessRequestApproveDto dto,
            UserDto userDto,
            [Frozen] Mock<IUserRepository> userRepoMock,
            [Sut] IUserService sut)
        {
            // Arrange
            userDto.AccessRequestStatusCd = AccessRequestStatuses.Approved;
            userRepoMock.Setup(x => x.GetUserByIdAsync(It.IsAny<long>(), It.IsAny<CancellationToken>())).ReturnsAsync(userDto);

            // Act
            var errors = await sut.ApproveAccessRequestAsync(dto, CancellationToken.None);

            // Assert
            Assert.Single(errors);
            Assert.True(errors.ContainsKey("entity"));
            Assert.Equal($"Unable to approve access request. The request is currently in status '{userDto.AccessRequestStatusCd}', which does not allow approval.", errors["entity"].First());
        }

        [Theory]
        [AutoDomainData]
        public async Task ApproveAccessRequest_OrganizationNotFound_ReturnsError(
            AccessRequestApproveDto dto,
            UserDto userDto,
            [Frozen] Mock<IUserRepository> userRepoMock,
            [Frozen] Mock<IOrganizationRepository> orgRepoMock,
            [Sut] IUserService sut)
        {
            // Arrange
            userRepoMock.Setup(x => x.GetUserByIdAsync(It.IsAny<long>(), It.IsAny<CancellationToken>())).ReturnsAsync(userDto);
            orgRepoMock.Setup(x => x.GetOrganizationByIdAsync(It.IsAny<long>(), It.IsAny<CancellationToken>())).ReturnsAsync((OrganizationDto)null!);

            // Act
            var errors = await sut.ApproveAccessRequestAsync(dto, CancellationToken.None);

            // Assert
            Assert.Single(errors);
            Assert.True(errors.ContainsKey("representedByOrganizationId"));
            Assert.Equal($"Organization ({dto.RepresentedByOrganizationId}) doesn't exist", errors["representedByOrganizationId"].First());
        }

        [Theory]
        [AutoDomainData]
        public async Task ApproveAccessRequest_NonIdirWithBcGovOrgType_ReturnsError(
            AccessRequestApproveDto dto,
            UserDto userDto,
            OrganizationDto orgDto,
            [Frozen] Mock<IUserRepository> userRepoMock,
            [Frozen] Mock<IOrganizationRepository> orgRepoMock,            
            [Sut] IUserService sut)
        {
            // Arrange
            userDto.IdentityProviderNm = "NonIdirProvider";
            userRepoMock.Setup(x => x.GetUserByIdAsync(It.IsAny<long>(), It.IsAny<CancellationToken>())).ReturnsAsync(userDto);
            orgDto.OrganizationType = OrganizationTypes.BCGov;
            orgRepoMock.Setup(x => x.GetOrganizationByIdAsync(It.IsAny<long>(), It.IsAny<CancellationToken>())).ReturnsAsync(orgDto);

            // Act
            var errors = await sut.ApproveAccessRequestAsync(dto, CancellationToken.None);

            // Assert
            Assert.Single(errors);
            Assert.True(errors.ContainsKey("representedByOrganizationId"));
            Assert.Equal($"Non IDIR account cannot be associated with {OrganizationTypes.BCGov} type organization", errors["representedByOrganizationId"].First());
        }


        private void SetupCurrentUser(Mock<ICurrentUser> currentUserMock)
        {
            currentUserMock.Setup(x => x.UserGuid).Returns(Guid.NewGuid());
            currentUserMock.Setup(x => x.DisplayName).Returns("Test User");
            currentUserMock.Setup(x => x.IdentityProviderNm).Returns("Test Provider");
            currentUserMock.Setup(x => x.FirstName).Returns("Test");
            currentUserMock.Setup(x => x.LastName).Returns("User");
            currentUserMock.Setup(x => x.EmailAddress).Returns("test@example.com");
            currentUserMock.Setup(x => x.BusinessNm).Returns("Test Business");
        }

        private void SetupUserRepository(Mock<IUserRepository> userRepoMock, UserDto? userDto1, UserDto userDto2)
        {
            int callCount = 0;

            userRepoMock.Setup(x => x.GetUserByCurrentUserAsync(It.IsAny<CancellationToken>()))
              .ReturnsAsync(() =>
              {
                  callCount++;
                  return callCount == 1 ? userDto1 : userDto2;
              });

            userRepoMock.Setup(x => x.CreateUserAsync(It.IsAny<UserCreateDto>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
            userRepoMock.Setup(x => x.GetAdminUsersAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new List<UserDto> { userDto2 });
        }

        private void SetupUnitOfWork(Mock<IUnitOfWork> unitOfWorkMock)
        {
            unitOfWorkMock.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask).Verifiable();
            unitOfWorkMock.Setup(x => x.BeginTransactionAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(Mock.Of<Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction>());
        }

        private void SetupOrganizationRepository(Mock<IOrganizationRepository> organizationRepoMock, OrganizationDto organizationDto)
        {
            organizationRepoMock.Setup(x => x.GetOrganizationTypesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new List<OrganizationTypeDto>
            {
                new OrganizationTypeDto { OrganizationType = "BCGov", OrganizationTypeNm = "BC Government Component" },
                new OrganizationTypeDto { OrganizationType = "Platform", OrganizationTypeNm = "Short Term Rental Platform" },
                new OrganizationTypeDto { OrganizationType = "LG", OrganizationTypeNm = "Local Government" },
            });

            organizationRepoMock.Setup(x => x.GetOrganizationsAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(new List<OrganizationDto>
            {
                organizationDto,
            });

            organizationRepoMock.Setup(x => x.GetOrganizationByIdAsync(It.IsAny<long>(), It.IsAny<CancellationToken>())).ReturnsAsync((long id) =>
            {
                return organizationDto;
            });
        }
        [Theory]
        [AutoDomainData]
        public async Task UpdateUserAsync_ValidDto_ReturnsNoErrors(
            UserUpdateDto dto,
            [Frozen] Mock<IUserRepository> userRepoMock,
            [Frozen] Mock<IOrganizationRepository> orgRepoMock,
            [Frozen] Mock<IRoleRepository> roleRepoMock,
            [Frozen] Mock<IUnitOfWork> unitOfWorkMock,
            [Sut] IUserService sut)
        {
            // Arrange
            userRepoMock.Setup(x => x.GetUserByIdAsync(dto.UserIdentityId, It.IsAny<CancellationToken>())).ReturnsAsync(new UserDto());
            orgRepoMock.Setup(x => x.GetOrganizationByIdAsync(dto.RepresentedByOrganizationId, It.IsAny<CancellationToken>())).ReturnsAsync(new OrganizationDto());
            roleRepoMock.Setup(x => x.DoesRoleCdExistAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);

            // Act
            var result = await sut.UpdateUserAsync(dto, CancellationToken.None);

            // Assert
            Assert.Empty(result);
            userRepoMock.Verify(x => x.UpdateUserAsync(dto, It.IsAny<CancellationToken>()), Times.Once);
            unitOfWorkMock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        }

        [Theory]
        [AutoDomainData]
        public async Task UpdateUserAsync_UserNotFound_ReturnsUserIdentityIdError(
            UserUpdateDto dto,
            [Frozen] Mock<IUserRepository> userRepoMock,
            [Sut] IUserService sut)
        {
            // Arrange
            userRepoMock.Setup(x => x.GetUserByIdAsync(dto.UserIdentityId, It.IsAny<CancellationToken>())).ReturnsAsync((UserDto)null);

            // Act
            var result = await sut.UpdateUserAsync(dto, CancellationToken.None);

            // Assert
            Assert.Contains("userIdentityId", result.Keys);
            Assert.Single(result["userIdentityId"]);
            Assert.Equal(string.Format(UserNotFoundError, dto.UserIdentityId), result["userIdentityId"].First());
        }

        [Theory]
        [AutoDomainData]
        public async Task UpdateUserAsync_OrganizationNotFound_ReturnsOrganizationIdError(
            UserUpdateDto dto,
            [Frozen] Mock<IUserRepository> userRepoMock,
            [Frozen] Mock<IOrganizationRepository> orgRepoMock,
            [Sut] IUserService sut)
        {
            // Arrange
            userRepoMock.Setup(x => x.GetUserByIdAsync(dto.UserIdentityId, It.IsAny<CancellationToken>())).ReturnsAsync(new UserDto());
            orgRepoMock.Setup(x => x.GetOrganizationByIdAsync(dto.RepresentedByOrganizationId, It.IsAny<CancellationToken>())).ReturnsAsync((OrganizationDto)null);

            // Act
            var result = await sut.UpdateUserAsync(dto, CancellationToken.None);

            // Assert
            Assert.Contains("representedByOrganizationId", result.Keys);
            Assert.Single(result["representedByOrganizationId"]);
            Assert.Equal(string.Format(OrgNotFoundError, dto.RepresentedByOrganizationId), result["representedByOrganizationId"].First());
        }

        [Theory]
        [AutoDomainData]
        public async Task UpdateUserAsync_RoleNotFound_ReturnsRoleCdError(
            UserUpdateDto dto,
            [Frozen] Mock<IUserRepository> userRepoMock,
            [Frozen] Mock<IOrganizationRepository> orgRepoMock,
            [Frozen] Mock<IRoleRepository> roleRepoMock,
            [Sut] IUserService sut)
        {
            // Arrange
            userRepoMock.Setup(x => x.GetUserByIdAsync(dto.UserIdentityId, It.IsAny<CancellationToken>())).ReturnsAsync(new UserDto());
            orgRepoMock.Setup(x => x.GetOrganizationByIdAsync(dto.RepresentedByOrganizationId, It.IsAny<CancellationToken>())).ReturnsAsync(new OrganizationDto());
            roleRepoMock.Setup(x => x.DoesRoleCdExistAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);

            // Act
            var result = await sut.UpdateUserAsync(dto, CancellationToken.None);

            // Assert
            Assert.Contains("roleCd", result.Keys);
        }

    }
}
