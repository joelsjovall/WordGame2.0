/// <reference types="vite/client" />

interface ViteTypeOptions {
  strictImportMetaEnv: unknown
}

interface ImportMetaEnv {
  readonly VITE_API_BASE_URL?: string
  // Public contact for privacy requests (privacy.md §9). Not a secret; shown on /privacy.
  readonly VITE_PRIVACY_CONTACT?: string
}
