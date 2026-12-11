#!/usr/bin/env bash
set -euo pipefail

log() {
    printf '[entrypoint] %s %s\n' "$(date -u +'%Y-%m-%dT%H:%M:%SZ')" "$*"
}

wait_for_tcp() {
    local target="$1"
    local timeout_seconds="${WAIT_TIMEOUT_SECONDS:-60}"
    local host="${target%:*}"
    local port="${target##*:}"

    if [[ -z "$host" || -z "$port" || "$host" == "$port" ]]; then
        log "WARN: invalid WAIT_FOR_TARGETS entry '$target' (expected host:port), skipping."
        return 0
    fi

    log "Waiting for $host:$port (timeout: ${timeout_seconds}s)..."
    local deadline=$(( $(date +%s) + timeout_seconds ))

    while true; do
        if timeout 2 bash -c "exec 3<>/dev/tcp/$host/$port" 2>/dev/null; then
            log "Dependency $host:$port is reachable."
            return 0
        fi

        if (( $(date +%s) >= deadline )); then
            log "ERROR: timed out waiting for $host:$port after ${timeout_seconds}s."
            return 1
        fi

        sleep 1
    done
}

# Optional comma-separated list of host:port dependencies (e.g. "postgres:5432,redis:6379").
if [[ -n "${WAIT_FOR_TARGETS:-}" ]]; then
    IFS=',' read -ra targets <<< "$WAIT_FOR_TARGETS"
    for raw_target in "${targets[@]}"; do
        target="${raw_target//[[:space:]]/}"
        if [[ -n "$target" ]]; then
            wait_for_tcp "$target"
        fi
    done
fi

# Guard against accidentally running Production with the template placeholder JWT secret.
if [[ "${ASPNETCORE_ENVIRONMENT:-Production}" == "Production" ]] \
    && [[ "${Jwt__Mode:-Issuer}" == "Issuer" ]] \
    && [[ -z "${Jwt__SigningKeys__0__PrivateKeyPem:-}" ]] \
    && [[ "${Jwt__SigningKeys__0__Secret:-PLEASE_ENTER_32_CHAR_SECRET_KEY_}" == "PLEASE_ENTER_32_CHAR_SECRET_KEY_" ]]; then
    if [[ "${STRICT_ENV_CHECK:-false}" == "true" ]]; then
        log "ERROR: Jwt__SigningKeys__0__Secret is still using the template placeholder in Production."
        exit 1
    fi
    log "WARN: Jwt__SigningKeys__0__Secret is still using the template placeholder in Production. Override Jwt__SigningKeys."
fi

log "Starting Void.Template (env=${ASPNETCORE_ENVIRONMENT:-Production}, port=${ASPNETCORE_HTTP_PORTS:-3399}, tz=${TZ:-UTC})..."

# Replace shell with dotnet so PID 1 receives SIGTERM/SIGINT directly for graceful shutdown.
exec dotnet /app/Void.Api.dll "$@"
