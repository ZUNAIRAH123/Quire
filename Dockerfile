# Stage 1: compile. The SDK image is large, so it is used only to build.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source

# Copy the project files first. Docker reuses the restored packages until one of these files changes.
COPY Directory.Build.props ./
COPY src/Quire.Web/Quire.Web.csproj src/Quire.Web/
RUN dotnet restore src/Quire.Web/Quire.Web.csproj

COPY src/ src/
RUN dotnet publish src/Quire.Web/Quire.Web.csproj -c Release -o /app --no-restore

# Stage 2: run. Only the small runtime image and the compiled app are shipped.
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

# Uploaded images and cookie keys live in /data, which Docker Compose keeps in a volume.
RUN mkdir -p /data/uploads /data/keys && chown -R $APP_UID /data
ENV ASPNETCORE_HTTP_PORTS=8080 \
    Uploads__Path=/data/uploads \
    Security__DataProtectionKeysPath=/data/keys

COPY --from=build /app .

# Do not run as root, so a break-in would have few rights inside the container.
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Quire.Web.dll"]
