import { useCallback, useEffect, useRef, useState, useSyncExternalStore } from "react";
import { useSearchParams } from "react-router-dom";
import { sessionModes, type SessionModeFilter } from "@/constants/catalog";
import { EmptyState } from "@/components/common/empty-state";
import { ErrorState } from "@/components/common/error-state";
import { PageLoader } from "@/components/common/page-loader";
import { AreaDropdown } from "@/features/marketplace/components/area-dropdown";
import { HomeHero } from "@/features/marketplace/components/home-hero";
import { InstructorList } from "@/features/marketplace/components/instructor-list";
import { ListingFilterBar } from "@/features/marketplace/components/listing-filter-bar";
import { useAreas } from "@/features/marketplace/hooks/use-areas";
import { useClosedAreaReset } from "@/features/marketplace/hooks/use-closed-area-reset";
import { useCities } from "@/features/marketplace/hooks/use-cities";
import { useInstructors } from "@/features/marketplace/hooks/use-instructors";
import { usePriceRange } from "@/features/marketplace/hooks/use-price-range";
import { useSiteBanner } from "@/features/marketplace/hooks/use-site";
import {
  clampListingPrices,
  clearListingFilters,
  listingFiltersEqual,
  listingFiltersNeedCleanup,
  readListingFilters,
  writeListingFilters,
  type ListingFilters,
} from "@/features/marketplace/utils/listing-filters";
import { useCityHydrated } from "@/hooks/use-city-hydrated";
import { usePageTitle } from "@/hooks/use-page-title";
import { ApiError, toUserMessage } from "@/services/http/api-error";
import { useAreaStore } from "@/stores/area-store";
import { useCityStore } from "@/stores/city-store";

function readMode(value: string | null): SessionModeFilter {
  if (value && sessionModes.includes(value as (typeof sessionModes)[number])) {
    return value as SessionModeFilter;
  }
  return "";
}

function useAreaHydrated() {
  return useSyncExternalStore(
    (onChange) => useAreaStore.persist.onFinishHydration(onChange),
    () => useAreaStore.persist.hasHydrated(),
    () => false,
  );
}

export function HomePage() {
  const cityId = useCityStore((state) => state.cityId);
  const clearCity = useCityStore((state) => state.clearCity);
  const areaName = useAreaStore((state) => state.areaName);
  const setArea = useAreaStore((state) => state.setArea);
  const clearArea = useAreaStore((state) => state.clearArea);
  const areaHydrated = useAreaHydrated();
  const cityHydrated = useCityHydrated();
  const cities = useCities();
  const city = cities.data?.find((item) => item.id === cityId)?.name ?? null;
  const areas = useAreas(cityId);
  const areaId = areas.data?.find((item) => item.name === areaName)?.id ?? null;
  const [areaOpen, setAreaOpen] = useState(false);
  const areaInputRef = useRef<HTMLInputElement | null>(null);
  const [searchParams, setSearchParams] = useSearchParams();
  const mode = readMode(searchParams.get("mode"));
  const filters = readListingFilters(searchParams);
  const hydrated = areaHydrated && cityHydrated;
  const areaFilterReady = !areaName || areas.isSuccess || areas.isError;
  const listing = Boolean(hydrated && cityId && city && areaFilterReady);
  const instructors = useInstructors(listing ? cityId : null, listing && areaName ? areaId : null, mode, 1, filters);
  const priceRange = usePriceRange(listing ? cityId : null, mode);
  const banner = useSiteBanner();
  useClosedAreaReset(hydrated ? cityId : null, hydrated ? city : null, hydrated ? areaName : null);
  usePageTitle(listing && city ? `Instructors in ${city}` : null);

  const replaceParams = useCallback((next: URLSearchParams) => {
    setSearchParams(next, { replace: true });
  }, [setSearchParams]);

  const setMode = (next: SessionModeFilter) => {
    const nextParams = new URLSearchParams(searchParams);
    if (next) nextParams.set("mode", next);
    else nextParams.delete("mode");
    replaceParams(nextParams);
  };

  const setFilters = (next: ListingFilters) => {
    replaceParams(writeListingFilters(searchParams, next));
  };

  useEffect(() => {
    if (!listingFiltersNeedCleanup(searchParams)) return;
    replaceParams(writeListingFilters(searchParams, readListingFilters(searchParams)));
  }, [replaceParams, searchParams]);

  useEffect(() => {
    if (!priceRange.isSuccess || !priceRange.data) return;
    const next = clampListingPrices(filters, priceRange.data);
    if (listingFiltersEqual(filters, next)) return;
    replaceParams(writeListingFilters(searchParams, next));
  }, [priceRange.isSuccess, priceRange.data, cityId, mode, filters, replaceParams, searchParams]);

  useEffect(() => {
    if (!(instructors.error instanceof ApiError) || instructors.error.status !== 400) return;
    if (instructors.error.code === "area_invalid") {
      clearArea();
      return;
    }
    if (instructors.error.code === "filter_invalid") return;
    clearCity();
    clearArea();
  }, [instructors.error, clearCity, clearArea]);

  if (!hydrated || cities.isLoading) return <PageLoader />;
  if (cities.isError) {
    return (
      <main className="mx-auto max-w-3xl px-4 py-8 sm:px-8">
        <ErrorState message={toUserMessage(cities.error)} onRetry={() => void cities.refetch()} />
      </main>
    );
  }
  if (!cities.data?.length) {
    return (
      <main className="mx-auto max-w-3xl px-4 py-8 sm:px-8">
        <EmptyState
          title="We're not live in any city yet"
          description="Cities will show up here once the marketplace lists them."
        />
      </main>
    );
  }

  if (!cityId || !city) return <PageLoader />;

  const modeLabel = mode || "any mode";

  return (
    <main>
      <HomeHero
        city={city}
        areaName={areaName}
        banner={banner.data}
        bannerLoading={banner.isLoading}
        onChangeArea={() => {
          setAreaOpen(true);
          areaInputRef.current?.focus();
        }}
      />
      <section className="mx-auto max-w-3xl space-y-5 px-4 py-6 sm:px-8">
        <AreaDropdown
          areas={areas.data ?? []}
          areaName={areaName}
          open={areaOpen}
          onOpenChange={setAreaOpen}
          onSelect={setArea}
          onClear={clearArea}
          inputRef={(node) => {
            areaInputRef.current = node;
          }}
        />
        <ListingFilterBar
          mode={mode}
          filters={filters}
          priceRange={priceRange.data}
          onModeChange={setMode}
          onFiltersChange={setFilters}
          onClear={() => replaceParams(clearListingFilters(searchParams))}
        />
        <InstructorList
          cityName={city}
          mode={mode}
          modeLabel={modeLabel}
          instructors={instructors.data}
          isLoading={instructors.isLoading || !areaFilterReady}
          isError={instructors.isError}
          error={instructors.error}
          onRetry={() => void instructors.refetch()}
          onShowOnline={() => setMode("Online")}
        />
      </section>
    </main>
  );
}
