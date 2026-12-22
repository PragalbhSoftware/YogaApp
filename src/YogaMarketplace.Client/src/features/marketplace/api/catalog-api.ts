import { http } from "@/services/http/http-client";
import type { Area, CatalogCity, PriceRange, PublicPolicy, SiteBanner } from "@/features/marketplace/types";
import type { SessionModeFilter } from "@/constants/catalog";

export const catalogApi = {
  areas(cityId: string) {
    return http.get<Area[]>("/api/areas", { params: { cityId } }).then((res) => res.data);
  },

  cities() {
    return http.get<CatalogCity[]>("/api/catalog/cities").then((res) => res.data);
  },

  priceRange(cityId: string, mode: SessionModeFilter) {
    return http
      .get<PriceRange>("/api/catalog/price-range", {
        params: {
          cityId,
          ...(mode ? { mode } : {}),
        },
      })
      .then((res) => res.data);
  },

  nearestCity(lat: number, lng: number) {
    return http.get<CatalogCity | "">("/api/catalog/cities/nearest", { params: { lat, lng } }).then((res) => {
      // Axios represents a 204 body as an empty string.
      if (res.status === 204 || res.data === "" || res.data == null) return null;
      return res.data;
    });
  },

  policy() {
    return http.get<PublicPolicy>("/api/policy").then((res) => res.data);
  },

  banner() {
    return http.get<SiteBanner>("/api/site/banner").then((res) => res.data);
  },
};
