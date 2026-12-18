FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY Directory.Build.props ./
COPY src/Backend/TeamTrack.Domain/TeamTrack.Domain.csproj src/Backend/TeamTrack.Domain/
COPY src/Backend/TeamTrack.Application/TeamTrack.Application.csproj src/Backend/TeamTrack.Application/
COPY src/Backend/TeamTrack.Infrastructure/TeamTrack.Infrastructure.csproj src/Backend/TeamTrack.Infrastructure/
COPY src/Backend/TeamTrack.Api/TeamTrack.Api.csproj src/Backend/TeamTrack.Api/
RUN dotnet restore src/Backend/TeamTrack.Api/TeamTrack.Api.csproj

COPY src/Backend/ src/Backend/
RUN dotnet publish src/Backend/TeamTrack.Api/TeamTrack.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
EXPOSE 5050
ENTRYPOINT ["dotnet", "TeamTrack.Api.dll"]
