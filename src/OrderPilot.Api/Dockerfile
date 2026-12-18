# ---------- Stage 1: build ----------
# The SDK image (~800 MB) only exists during the build; it is not shipped.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy only the project files first, then restore. Docker caches this layer,
# so NuGet packages are re-downloaded only when a .csproj changes, not on every code edit.
COPY src/OrderPilot.Core/OrderPilot.Core.csproj src/OrderPilot.Core/
COPY src/OrderPilot.Api/OrderPilot.Api.csproj   src/OrderPilot.Api/
RUN dotnet restore src/OrderPilot.Api/OrderPilot.Api.csproj

COPY src/ src/
RUN dotnet publish src/OrderPilot.Api/OrderPilot.Api.csproj -c Release -o /app --no-restore

# ---------- Stage 2: runtime ----------
# Small ASP.NET runtime image (~220 MB) with only the published output.
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app .

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

# Run as the built-in non-root user, not root.
USER $APP_UID
ENTRYPOINT ["dotnet", "OrderPilot.Api.dll"]
