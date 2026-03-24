# Build stage
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

COPY RailwayLogistics.sln ./
COPY Proto/ ./Proto/
COPY Services/TrainService/TrainService.csproj ./Services/TrainService/

RUN dotnet restore Services/TrainService/TrainService.csproj

COPY Services/TrainService/ ./Services/TrainService/

RUN dotnet publish Services/TrainService/TrainService.csproj -c Release -o /app/publish

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app

COPY --from=build /app/publish ./

EXPOSE 5002

ENV ASPNETCORE_URLS=http://0.0.0.0:5002

ENTRYPOINT ["dotnet", "TrainService.dll"]
