const STORAGE_KEY = 'accessToken'
const scalarFetch = window.fetch.bind(window)
let scalarReference

const readStoredToken = () => {
  try {
    return localStorage.getItem(STORAGE_KEY) ?? ''
  } catch {
    return ''
  }
}

let accessToken = readStoredToken()

const authentication = (token) => ({
  preferredSecurityScheme: token ? 'Bearer' : [],
  securitySchemes: {
    Bearer: { token },
  },
})

const scalarConfiguration = {
  authentication: authentication(accessToken),
  tagsSorter: (left, right) => {
    const leftOrder = left['x-order'] ?? Number.MAX_SAFE_INTEGER
    const rightOrder = right['x-order'] ?? Number.MAX_SAFE_INTEGER
    return leftOrder - rightOrder || left.name.localeCompare(right.name)
  },
}

// The ASP.NET bootstrap loads this module before creating the reference. Keep the public
// instance so later login/storage changes update Scalar's state, rather than its DOM inputs.
const createApiReference = window.Scalar.createApiReference
window.Scalar.createApiReference = function (...args) {
  window.Scalar.createApiReference = createApiReference
  scalarReference = createApiReference.apply(this, args)
  return scalarReference
}

const applyToken = (token) => {
  accessToken = token
  scalarConfiguration.authentication = authentication(token)
  if (scalarReference) {
    // updateConfiguration replaces the configuration, so preserve the sources/theme/etc.
    scalarReference.updateConfiguration({
      ...scalarReference.getConfiguration(),
      authentication: authentication(token),
    })
  }
}

const storeToken = (token) => {
  try {
    if (token) {
      localStorage.setItem(STORAGE_KEY, token)
    } else {
      localStorage.removeItem(STORAGE_KEY)
    }
  } catch {
    // Scalar can still use its in-memory token if browser storage is unavailable.
  }
  applyToken(token)
}

const syncDashboardCookie = async (token) => {
  // A non-admin may log in normally even though the dashboard denies a cookie.
  try {
    await scalarFetch('/portal/session', {
      method: 'POST',
      credentials: 'same-origin',
      headers: { 'Content-Type': 'application/json', Authorization: `Bearer ${token}` },
      body: JSON.stringify({ accessToken: token }),
    })
  } catch {
    // Dashboard access is optional; a network failure does not undo a successful API login.
  }
}

scalarConfiguration.onResponseReceived = async ({ request, response }) => {
  const url = new URL(request.url, window.location.href)

  // Observe only our own auth API responses through Scalar's supported response hook.
  // Scalar applies the selected auth scheme; leave manual/API-key and external requests alone.
  if (url.origin !== window.location.origin || request.method.toUpperCase() !== 'POST' || !response.ok) {
    return
  }

  const path = url.pathname.replace(/\/+$/, '').toLowerCase()
  if (path.endsWith('/api/auth/login') || path.endsWith('/api/auth/refresh')) {
    try {
      const result = await response.clone().json()
      const token = result?.data?.accessToken
      if (result?.success && typeof token === 'string' && token) {
        storeToken(token)
        await syncDashboardCookie(token)
      }
    } catch {
      // Leave the original response untouched if it is not a successful token response.
    }
  } else if (path.endsWith('/api/auth/logout') || path === '/portal/logout') {
    if (path !== '/portal/logout') {
      await scalarFetch('/portal/logout', { method: 'POST', credentials: 'same-origin' })
    }
    storeToken('')
  }
}

// localStorage events reach the other tabs. Re-read on pageshow too, including back/forward cache.
window.addEventListener('storage', (event) => {
  if (event.storageArea === localStorage && (event.key === STORAGE_KEY || event.key === null)) {
    applyToken(readStoredToken())
  }
})
window.addEventListener('pageshow', () => {
  const token = readStoredToken()
  if (token !== accessToken) applyToken(token)
})

export default scalarConfiguration
