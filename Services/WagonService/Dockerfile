# Build stage
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

COPY RailwayLogistics.sln ./
COPY Proto/ ./Proto/
COPY Services/WagonService/WagonService.csproj ./Services/WagonService/

RUN dotnet restore Services/WagonService/WagonService.csproj

COPY Services/WagonService/ ./Services/WagonService/

RUN dotnet publish Services/WagonService/WagonService.csproj -c Release -o /app/publish

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app

COPY --from=build /app/publish ./

EXPOSE 5001

ENV ASPNETCORE_URLS=http://0.0.0.0:5001

ENTRYPOINT ["dotnet", "WagonService.dll"]
