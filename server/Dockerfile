FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
COPY . .
RUN dotnet restore
RUN dotnet publish "StrDss.Api/StrDss.Api.csproj" -c Release -o /app/published-app --no-restore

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
