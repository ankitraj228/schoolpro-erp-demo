const rootDomain = (import.meta.env.VITE_SCHOOL_ROOT_DOMAIN || "example.test").toLowerCase();

const recentSchoolKey = "schoolpro.last-school";

export function isLoopbackHost(hostname: string) {
  return hostname === "localhost" || hostname === "127.0.0.1";
}

export function usesSchoolQuery(hostname = window.location.hostname) {
  return isLoopbackHost(hostname) || hostname.endsWith(".vercel.app");
}

export function rememberSchool(slug: string) {
  if (usesSchoolQuery()) sessionStorage.setItem(recentSchoolKey, slug);
}

export function rememberedSchool() {
  return usesSchoolQuery() ? sessionStorage.getItem(recentSchoolKey) ?? undefined : undefined;
}

export function tenantSlugFromHostname(hostname: string, search: string) {
  if (usesSchoolQuery(hostname)) {
    return new URLSearchParams(search).get("school")?.toLowerCase() || null;
  }
  const suffix = hostname.endsWith(".localhost") ? ".localhost" : `.${rootDomain}`;
  if (!hostname.endsWith(suffix)) return null;
  const slug = hostname.slice(0, -suffix.length);
  return /^[a-z0-9-]+$/.test(slug) ? slug : null;
}

export function schoolWelcomePath(slug?: string, hostname = window.location.hostname) {
  return slug && usesSchoolQuery(hostname)
    ? `/?school=${encodeURIComponent(slug)}`
    : "/";
}
