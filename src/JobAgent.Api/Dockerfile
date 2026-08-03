FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src
COPY JobAgent.sln ./
COPY src/JobAgent.Domain/JobAgent.Domain.csproj src/JobAgent.Domain/
COPY src/JobAgent.Application/JobAgent.Application.csproj src/JobAgent.Application/
COPY src/JobAgent.Infrastructure/JobAgent.Infrastructure.csproj src/JobAgent.Infrastructure/
COPY src/JobAgent.Api/JobAgent.Api.csproj src/JobAgent.Api/
RUN dotnet restore src/JobAgent.Api/JobAgent.Api.csproj
COPY src/ ./src/
RUN dotnet publish src/JobAgent.Api/JobAgent.Api.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS final
WORKDIR /app
RUN mkdir -p /app/uploads
COPY --from=build /app/publish .
EXPOSE 8080
ENTRYPOINT ["dotnet", "JobAgent.Api.dll"]
