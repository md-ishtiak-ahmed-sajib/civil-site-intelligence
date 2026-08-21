FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
RUN dotnet restore tools/CivilSite.FdotIngest/CivilSite.FdotIngest.csproj
RUN dotnet publish tools/CivilSite.FdotIngest/CivilSite.FdotIngest.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/runtime:10.0 AS final
WORKDIR /app
COPY --from=build /app .
ENTRYPOINT ["dotnet", "CivilSite.FdotIngest.dll"]
