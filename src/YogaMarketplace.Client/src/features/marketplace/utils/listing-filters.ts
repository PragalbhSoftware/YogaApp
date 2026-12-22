export function filterAreaOptions<T extends { name: string }>(options: T[], query: string, selectedName: string) {
  const needle = query.trim().toLowerCase();
  if (!needle || needle === selectedName.toLowerCase()) return options;
  return options.filter((option) => option.name.toLowerCase().includes(needle));
}

export const listingGenders = ["Female", "Male", "Other"] as const;

export type ListingGender = (typeof listingGenders)[number];

export type ListingFilters = {
  minPrice: string | null;
  maxPrice: string | null;
  minRating: string | null;
  gender: ListingGender | null;
  availableToday: boolean;
};

export const emptyListingFilters: ListingFilters = {
  minPrice: null,
  maxPrice: null,
  minRating: null,
  gender: null,
  availableToday: false,
};

const filterKeys = ["minPrice", "maxPrice", "minRating", "gender", "availableToday"] as const;

function parsePrice(value: string | null): string | null {
  if (value == null || value.trim() === "") return null;
  const price = Number(value);
  if (!Number.isFinite(price) || price < 0) return null;
  return String(price);
}

function parseRating(value: string | null): string | null {
  if (value == null || value.trim() === "") return null;
  const rating = Number(value);
  if (!Number.isFinite(rating) || rating < 1 || rating > 5) return null;
  return String(rating);
}

function parseGender(value: string | null): ListingGender | null {
  if (!value) return null;
  const match = listingGenders.find((item) => item.toLowerCase() === value.trim().toLowerCase());
  return match ?? null;
}

export function readListingFilters(params: URLSearchParams): ListingFilters {
  const minPrice = parsePrice(params.get("minPrice"));
  const maxPrice = parsePrice(params.get("maxPrice"));
  const inverted = minPrice != null && maxPrice != null && Number(minPrice) > Number(maxPrice);
  return {
    minPrice: inverted ? null : minPrice,
    maxPrice: inverted ? null : maxPrice,
    minRating: parseRating(params.get("minRating")),
    gender: parseGender(params.get("gender")),
    availableToday: params.get("availableToday")?.trim().toLowerCase() === "true",
  };
}

export function listingFiltersNeedCleanup(params: URLSearchParams): boolean {
  const filters = readListingFilters(params);
  if (params.has("minPrice") && filters.minPrice == null) return true;
  if (params.has("maxPrice") && filters.maxPrice == null) return true;
  if (params.has("minRating") && filters.minRating == null) return true;
  if (params.has("gender") && filters.gender == null) return true;
  const today = params.get("availableToday");
  if (today != null && today.trim().toLowerCase() !== "true" && today.trim().toLowerCase() !== "false") return true;
  return false;
}

export function writeListingFilters(params: URLSearchParams, filters: ListingFilters): URLSearchParams {
  const next = new URLSearchParams(params);
  setOrDelete(next, "minPrice", filters.minPrice);
  setOrDelete(next, "maxPrice", filters.maxPrice);
  setOrDelete(next, "minRating", filters.minRating);
  setOrDelete(next, "gender", filters.gender);
  if (filters.availableToday) next.set("availableToday", "true");
  else next.delete("availableToday");
  return next;
}

export function clearListingFilters(params: URLSearchParams): URLSearchParams {
  const next = new URLSearchParams(params);
  for (const key of filterKeys) next.delete(key);
  next.delete("mode");
  return next;
}

export function clampListingPrices(
  filters: ListingFilters,
  limits: { minPrice: number | null; maxPrice: number | null },
): ListingFilters {
  if (limits.minPrice == null || limits.maxPrice == null) {
    return { ...filters, minPrice: null, maxPrice: null };
  }

  const clamp = (value: string | null) => {
    if (value == null) return null;
    const price = Number(value);
    if (!Number.isFinite(price)) return null;
    return String(Math.min(limits.maxPrice!, Math.max(limits.minPrice!, price)));
  };

  const minPrice = clamp(filters.minPrice);
  const maxPrice = clamp(filters.maxPrice);
  if (minPrice != null && maxPrice != null && Number(minPrice) > Number(maxPrice)) {
    return { ...filters, minPrice: null, maxPrice: null };
  }
  return { ...filters, minPrice, maxPrice };
}

export function listingFiltersEqual(left: ListingFilters, right: ListingFilters) {
  return (
    left.minPrice === right.minPrice &&
    left.maxPrice === right.maxPrice &&
    left.minRating === right.minRating &&
    left.gender === right.gender &&
    left.availableToday === right.availableToday
  );
}

function setOrDelete(params: URLSearchParams, key: string, value: string | null) {
  if (value != null && value !== "") params.set(key, value);
  else params.delete(key);
}
