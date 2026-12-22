import { useQuery } from "@tanstack/react-query";
import type { SessionModeFilter } from "@/constants/catalog";
import { catalogApi } from "@/features/marketplace/api/catalog-api";

export function usePriceRange(cityId: string | null, mode: SessionModeFilter) {
  return useQuery({
    queryKey: ["catalog-price-range", cityId, mode],
    queryFn: () => catalogApi.priceRange(cityId ?? "", mode),
    enabled: Boolean(cityId),
  });
}
