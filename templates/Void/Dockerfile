FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy project files first for better Docker layer caching on restore.
COPY ["src/Void.Message/Void.Message.csproj", "src/Void.Message/"]
COPY ["src/Void.Core/Void.Core.csproj", "src/Void.Core/"]
COPY ["src/Void.Composition/Void.Composition.csproj", "src/Void.Composition/"]
COPY ["src/Void.Api/Void.Api.csproj", "src/Void.Api/"]

RUN dotnet restore "src/Void.Api/Void.Api.csproj"

# Copy runtime source projects (excludes test projects).
COPY ["src/Void.Message/", "src/Void.Message/"]
COPY ["src/Void.Core/", "src/Void.Core/"]
COPY ["src/Void.Composition/", "src/Void.Composition/"]
COPY ["src/Void.Api/", "src/Void.Api/"]

RUN dotnet publish "src/Void.Api/Void.Api.csproj" \
    -c Release \
    -o /app/publish \
    --no-restore \
    /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

ENV ASPNETCORE_HTTP_PORTS=3399 \
    DOTNET_EnableDiagnostics=0 \
    TZ=UTC

EXPOSE 3399

COPY --from=build /app/publish .
COPY ["entrypoint.sh", "/app/entrypoint.sh"]

# Normalize permissions (handles 0600 host files), line endings (Windows checkouts), and executable bit before dropping root.
RUN chmod -R a+rX /app && sed -i 's/\r$//' /app/entrypoint.sh && chmod +x /app/entrypoint.sh

USER $APP_UID

HEALTHCHECK --interval=30s --timeout=5s --start-period=20s --retries=3 \
    CMD ["/bin/bash", "-c", "exec 3<>/dev/tcp/127.0.0.1/${ASPNETCORE_HTTP_PORTS:-3399} && printf 'GET /health HTTP/1.1\\r\\nHost: localhost\\r\\nConnection: close\\r\\n\\r\\n' >&3 && grep -q '200 OK' <&3"]

ENTRYPOINT ["/app/entrypoint.sh"]