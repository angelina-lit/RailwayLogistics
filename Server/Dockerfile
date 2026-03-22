# Build stage
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

COPY Station.sln ./
COPY Proto/ ./Proto/
COPY Server/ ./Server/

RUN dotnet restore Server/Server.csproj
RUN dotnet publish Server/Server.csproj -c Release -o /app/publish

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app

COPY --from=build /app/publish ./

EXPOSE 5296

ENV ASPNETCORE_URLS=http://0.0.0.0:5296

ENTRYPOINT ["dotnet", "Server.dll"]
