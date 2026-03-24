# Build stage
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

COPY RailwayLogistics.sln ./
COPY Web/Web.csproj ./Web/

RUN dotnet restore Web/Web.csproj

COPY Web/ ./Web/

RUN dotnet publish Web/Web.csproj -c Release -o /app/publish

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app

COPY --from=build /app/publish ./

EXPOSE 5041

ENV ASPNETCORE_URLS=http://0.0.0.0:5041

ENTRYPOINT ["dotnet", "Web.dll"]
