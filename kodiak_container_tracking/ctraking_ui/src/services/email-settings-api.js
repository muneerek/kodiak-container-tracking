export function emailSettingsApi(request) {
  return {
    get: () => request('/settings/email'),
    save: (version, body) => request('/settings/email', {method:'PUT', version, body})
  };
}
