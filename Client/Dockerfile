# Build stage
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

COPY Station.sln ./
COPY Proto/ ./Proto/
COPY Server/Server.csproj ./Server/Server.csproj
COPY Client/ ./Client/

RUN dotnet restore Client/Client.csproj
RUN dotnet publish Client/Client.csproj -c Release -o /app/publish

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app

COPY --from=build /app/publish ./

EXPOSE 8080

ENV ASPNETCORE_URLS=http://0.0.0.0:8080

ENTRYPOINT ["dotnet", "Client.dll"]
