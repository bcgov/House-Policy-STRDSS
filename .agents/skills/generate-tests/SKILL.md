---
name: generate-tests
description: Generate unit and integration tests for House-Policy-STRDSS backend (.NET) and frontend (Angular) code using detected project frameworks, existing fixtures, mocking conventions, and GitNexus dependency analysis. Use when adding test coverage, writing unit or integration tests for new or modified code, or filling test gaps in this repository.
---

# Generate Tests

Generate targeted, convention-compliant tests for `bcgov/House-Policy-STRDSS` following `AGENTS.md` and the repository's existing test suites.

## Trigger Conditions

Use this skill when the user:
- Asks to generate, add, or expand unit or integration tests for a class, method, service, repository, component, guard, interceptor, or pipe.
- Asks to improve test coverage or add regression tests for a bug fix or feature branch.
- Asks to write tests matching `House-Policy-STRDSS` conventions.

## Inputs

Accept one or more of:
- **Target implementation**: File path(s), symbol name(s), or a branch diff (`git diff`) requiring tests.
- **Test scope** (optional): Unit, integration, or both (inferred from target layer if omitted).
- **Specific scenarios** (optional): Bug repros, edge cases, or acceptance criteria to prioritize.

## Guardrails

- **Do not modify application code** unless the user explicitly asks to fix a bug or refactor for testability.
- **Detect frameworks—never assume**: Always inspect the target `.csproj` / `server/Directory.Packages.props` (for C#/.NET) or `frontend/package.json` / `frontend/vitest.config.ts` (for frontend) before writing tests.
- **Respect license holds**: Do not introduce paid-license dependencies (e.g., `FluentAssertions >= 8`, `AutoMapper`, `MediatR`).
- **GitNexus for discovery only**: Use `user-gitnexus` to trace dependencies and callers, never as a substitute for running tests. If GitNexus is unavailable or stale, fall back to `Grep`, `Glob`, and direct file reads.
- **No skipped tests or production data**: Never add `describe.skip` / `[Fact(Skip = ...)]` for new tests, and never use production data (even scrubbed) in fixtures or integration tests.
- **Minimal, focused diffs**: Follow existing conventions and avoid unrelated refactoring.

## Workflow

Execute steps 1–9 in order.

### 1. Analyze the Implementation Requiring Tests
Read the full target file(s) and surrounding types. Identify:
- Public/internal entry points, return types, side effects, and state mutations.
- Validation rules (`IFieldValidatorService`), authorization attributes (`[ApiAuthorize]`), concurrency/transaction behavior (`IUnitOfWork`, `DssDbContextPartial`), and error paths.
- For Angular components/services: zoneless `OnPush` change detection, `HttpClient` calls, RxJS streams, and interceptor/guard behavior.

### 2. Identify Dependencies
List all constructor-injected interfaces, base classes (`ServiceBase`, `RepositoryBase<T>`, `DatabaseTestBase`), static helpers, EF Core `DbContext` / raw SQL calls, and external clients.

### 3. Detect Frameworks & Inspect Existing Tests and Utilities
Before writing any test code, inspect the project configuration and sibling test files:

- **C# / .NET (`server/`)**:
  - Read `server/StrDss.Test/StrDss.Test.csproj`, `server/StrDss.Data.IntegrationTest/StrDss.Data.IntegrationTest.csproj`, and `server/Directory.Packages.props` to confirm the active test runner, assertion library, mocking library, and fixture packages.
  - Current repo stack (verify before assuming):
    - **Unit (`server/StrDss.Test/`)**: `xunit.v3`, `Moq`, `AutoFixture`, `AutoFixture.AutoMoq`, `AutoFixture.Xunit3`.
    - **Integration (`server/StrDss.Data.IntegrationTest/`)**: `xunit.v3`, `Testcontainers.PostgreSql` (`postgis/postgis:18-3.6`).
  - Inspect sibling `*Should.cs` files and shared utilities:
    - Unit: `AutoDomainDataAttribute.cs`, `SutAttribute.cs`, `AutoDomainDataBuilder/*`, `ControllerActionsShouldBeAuthorized.cs`, `ApiDtoContractShould.cs`.
    - Integration: `DatabaseTestBase.cs`, `PostgresFixture.cs`, `RepositoryTestData.cs`, `RentalListingQueryTestBase.cs`, `Interceptors/ExecuteReaderAsyncCountingInterceptor.cs`, `Interceptors/CommandTextCapturingInterceptor.cs`, `RepositoryCoverageShould.cs`.
- **Frontend (`frontend/`)**:
  - Read `frontend/package.json` and `frontend/vitest.config.ts` to confirm the active test framework and runner.
  - Current repo stack (verify before assuming): `vitest` 5 + `jsdom`, Angular `TestBed`, `provideHttpClientTesting()`, `vi.fn()`.
  - Inspect co-located `*.spec.ts` files for similar components, services, guards, pipes, or interceptors.

### 4. Use GitNexus MCP for Dependency & Call-Path Discovery (When Useful)
When `user-gitnexus` is available and its index matches `HEAD`, use `context` or `impact` on target symbols to discover callers, callees, and coupled components that inform edge cases and regression tests.

Account for known repository gaps and verify with source reads / `Grep`:
- `impact` on C# DI interfaces (e.g., `I*Repository`, `I*Service`) can miss constructor-injected consumers.
- `route_map` does not map ASP.NET Core endpoints to Angular `HttpClient` calls.
- Raw SQL, PostgreSQL views, triggers, and stored procedures are not tracked in the graph.

If GitNexus is unavailable or stale, skip it and use `Grep` and file reads.

### 5. Identify Test Scenarios
Plan coverage across four categories before writing code:
- **Positive (happy path)**: Valid inputs, expected return values, state updates, and verified collaborator calls.
- **Negative**: Invalid inputs, missing records, unauthorized/forbidden states, validation errors (`422` / error dictionary entries).
- **Boundary**: Empty collections, `null`/whitespace strings, min/max values, paging/sorting limits, `CancellationToken` propagation, heavy-column exclusion (`AreaGeometry`, `SourceAttributesJson`).
- **Error**: Exceptions from dependencies, concurrency conflicts (`DbUpdateConcurrencyException`), HTTP `401`/`422`/`500` responses, malformed payloads.

### 6. Generate Tests Using Project Conventions
Place tests in the appropriate suite and follow repository naming and structure:

| Target Layer | Test Project / Location | Naming & Pattern |
|---|---|---|
| Backend service / validator / controller / job | `server/StrDss.Test/<Target>Should.cs` | `*Should` class; `<MethodOrBehavior>_<Scenario>_<ExpectedOutcome>` methods; `[Theory, AutoDomainData]`, `[Frozen] Mock<I*>`, `[Sut]` |
| Backend repository / SQL query | `server/StrDss.Data.IntegrationTest/{RepositoryName}Should.cs` | Derive from `DatabaseTestBase`; `[Collection(PostgresCollection.Name)]`, `[Trait("Category", "Integration")]`; use real `CreateDbContext()` |
| Frontend component / service / guard / interceptor / pipe | Co-located `frontend/src/**/*.spec.ts` | Vitest `describe`/`it`/`expect`, `TestBed`, `vi.fn()`, `provideHttpClientTesting()` + `httpMock.verify()` in `afterEach` |

### 7. Reuse Existing Fixtures and Mocking Utilities
- **Backend unit**: Reuse `[AutoDomainData]`, `[Frozen]`, `[Sut]`, and existing `AutoDomainDataBuilder/*` customizations. Add a new customization only when a complex DTO cannot be constructed cleanly otherwise.
- **Backend integration**: Query the initialized baseline via `DbContext` / `CreateDbContext()` rather than inserting ad-hoc replacement data for read tests; reuse `ExecuteReaderAsyncCountingInterceptor` and `CommandTextCapturingInterceptor` for query-count and projection assertions.
- **Frontend**: Reuse `provideHttpClient(withInterceptors([...]))` + `provideHttpClientTesting()`, `vi.fn()` mocks for services/Keycloak/Router, and explicit `fixture.detectChanges()` for zoneless `OnPush` components.

### 8. Run Relevant Tests When Permitted
Execute the narrowest command that covers the generated tests:

```bash
# Backend unit tests (targeted)
dotnet test ./server/StrDss.Test/StrDss.Test.csproj --filter "FullyQualifiedName~<TestClassName>"

# Backend unit suite (CI parity, excludes Integration)
dotnet test ./server/server.sln --filter "Category!=Integration"

# Backend data integration tests (requires Docker + scrubbed database-init/*.sql)
dotnet test ./server/StrDss.Data.IntegrationTest/StrDss.Data.IntegrationTest.csproj --filter "FullyQualifiedName~<TestClassName>"

# Frontend unit tests (from frontend/)
npm test -- --no-watch
```

If a suite cannot run in the current environment (e.g., Docker unavailable for Testcontainers), state that explicitly—never claim unexecuted tests passed.

### 9. Report Test Results and Coverage Gaps
Summarize the work clearly using the output format below.

## Examples

### Example 1: Backend Unit Test (`server/StrDss.Test/`)
```csharp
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
    userRepoMock.Setup(x => x.GetUserByCurrentUserAsync(It.IsAny<CancellationToken>()))
        .ReturnsAsync((UserDto?)null);
    organizationRepoMock.Setup(x => x.GetOrganizationByIdAsync(dto.OrganizationId, It.IsAny<CancellationToken>()))
        .ReturnsAsync(organizationDto);

    // Act
    var result = await sut.CreateAccessRequestAsync(dto, CancellationToken.None);

    // Assert
    Assert.Empty(result);
    unitOfWorkMock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.AtLeastOnce);
}
```

### Example 2: Frontend Interceptor/Service Test (`frontend/src/**/*.spec.ts`)
```typescript
describe('authInterceptor', () => {
  let http: HttpClient;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpClient);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('does not attach bearer token outside /api', () => {
    http.get('/apix').subscribe();
    expect(httpMock.expectOne('/apix').request.headers.has('Authorization')).toBe(false);
  });
});
```

## Output Format

Report results with these sections:
1. **Target & Detected Frameworks**: Files tested and frameworks verified from project config.
2. **Generated / Updated Tests**: File paths and brief list of added test cases (positive, negative, boundary, error).
3. **Execution Results**: Exact commands run and pass/fail counts (or why execution was skipped).
4. **Coverage Gaps & Follow-Ups**: Untested paths (e.g., DB-only behavior needing Testcontainers, unmockable static calls, or contract tests like `ApiDtoContractShould` / `RepositoryCoverageShould`).

## Validation Checklist

Before finishing, verify:
- [ ] Frameworks were detected from `.csproj`/`Directory.Packages.props` or `package.json`/`vitest.config.ts`.
- [ ] Existing fixtures, builders, interceptors, and mocking helpers were reused.
- [ ] Naming matches `*Should` + `<MethodOrBehavior>_<Scenario>_<ExpectedOutcome>` (backend) or co-located `*.spec.ts` (frontend).
- [ ] No application code was modified unless explicitly requested.
- [ ] Relevant tests were executed (when permitted) and all reported results reflect actual runs.
