# Build stage
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

COPY RailwayLogistics.sln ./
COPY Proto/ ./Proto/
COPY Services/StationService/StationService.csproj ./Services/StationService/

RUN dotnet restore Services/StationService/StationService.csproj

COPY Services/StationService/ ./Services/StationService/

RUN dotnet publish Services/StationService/StationService.csproj -c Release -o /app/publish

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app

COPY --from=build /app/publish ./

EXPOSE 5003

ENV ASPNETCORE_URLS=http://0.0.0.0:5003

ENTRYPOINT ["dotnet", "StationService.dll"]
