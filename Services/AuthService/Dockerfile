# Build stage
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

COPY RailwayLogistics.sln ./
COPY Proto/ ./Proto/
COPY Services/AuthService/AuthService.csproj ./Services/AuthService/

RUN dotnet restore Services/AuthService/AuthService.csproj

COPY Services/AuthService/ ./Services/AuthService/

RUN dotnet publish Services/AuthService/AuthService.csproj -c Release -o /app/publish

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app

COPY --from=build /app/publish ./

EXPOSE 5004

ENV ASPNETCORE_URLS=http://0.0.0.0:5004

ENTRYPOINT ["dotnet", "AuthService.dll"]
