# Build with the SDK, then run on the much smaller runtime image.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
# Packages are restored first, so that code changes do not download them again.
COPY src/HyperCore.Api/HyperCore.Api.csproj ./
RUN dotnet restore
COPY src/HyperCore.Api/ ./
RUN dotnet publish -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app ./
# Folders for uploaded images and sign-in keys, writable by the unprivileged user.
RUN mkdir -p /data/storage /home/app/.aspnet && chown -R $APP_UID /data/storage /home/app/.aspnet
USER $APP_UID
ENTRYPOINT ["dotnet", "HyperCore.Api.dll"]
