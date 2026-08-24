FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
RUN dotnet restore tools/CivilSite.ReleaseOps/CivilSite.ReleaseOps.csproj
RUN dotnet publish tools/CivilSite.ReleaseOps/CivilSite.ReleaseOps.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/runtime:10.0 AS final
WORKDIR /app
COPY --from=build --chown=$APP_UID:$APP_UID /app .
USER $APP_UID
ENTRYPOINT ["dotnet", "CivilSite.ReleaseOps.dll"]
