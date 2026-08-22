FROM mcr.microsoft.com/dotnet/aspnet:10.0.109 AS base
WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:10.0.109 AS build
WORKDIR /src
COPY ["src/GameHub.Api/GameHub.Api.csproj", "GameHub.Api/"]
RUN dotnet restore "GameHub.Api/GameHub.Api.csproj"
COPY src/GameHub.Api/ GameHub.Api/
WORKDIR "/src/GameHub.Api"
RUN dotnet publish -c Release -o /app/publish

FROM base AS final
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "GameHub.Api.dll"]