FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
COPY . .
# ReadyToRun precompiles app assemblies to native code to cut JIT work at startup.
# The runtime identifier and PublishReadyToRun must both be supplied at restore time
# so the crossgen compiler package is downloaded.
RUN dotnet restore "StrDss.Api/StrDss.Api.csproj" -r linux-x64 -p:PublishReadyToRun=true
RUN dotnet publish "StrDss.Api/StrDss.Api.csproj" -c Release -r linux-x64 --self-contained false -p:PublishReadyToRun=true --no-restore -o /app/published-app

FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS runtime

# Apply Ubuntu security patches
USER root
RUN apt-get update \
    && apt-get upgrade -y --no-install-recommends \
    && rm -rf /var/lib/apt/lists/*
USER $APP_UID

WORKDIR /app
COPY --from=build /app/published-app .
EXPOSE 8080
ENV TZ=America/Vancouver
ENTRYPOINT ["dotnet", "StrDss.Api.dll"]
