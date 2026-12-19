FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ["src/GameHub.Api/GameHub.Api.csproj", "GameHub.Api/"]
RUN dotnet restore "GameHub.Api/GameHub.Api.csproj"
COPY src/GameHub.Api/ GameHub.Api/
WORKDIR "/src/GameHub.Api"
RUN --mount=type=secret,id=sixlabors,required=true \
    dotnet publish -c Release -o /app/publish -p:SixLaborsLicenseFile=/run/secrets/sixlabors

FROM base AS final
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "GameHub.Api.dll"]