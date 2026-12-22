import { describe, expect, it } from "vitest";
import {
  clampListingPrices,
  clearListingFilters,
  filterAreaOptions,
  listingFiltersNeedCleanup,
  readListingFilters,
  writeListingFilters,
} from "@/features/marketplace/utils/listing-filters";

describe("listing filters", () => {
  it("reads valid URL values and ignores invalid ones", () => {
    const params = new URLSearchParams(
      "minPrice=400&maxPrice=900&minRating=4.5&gender=female&availableToday=true&ref=share",
    );
    expect(readListingFilters(params)).toEqual({
      minPrice: "400",
      maxPrice: "900",
      minRating: "4.5",
      gender: "Female",
      availableToday: true,
    });

    const bad = new URLSearchParams("minPrice=-1&minRating=9&gender=Unknown&availableToday=yes");
    expect(readListingFilters(bad)).toEqual({
      minPrice: null,
      maxPrice: null,
      minRating: null,
      gender: null,
      availableToday: false,
    });
    expect(listingFiltersNeedCleanup(bad)).toBe(true);
  });

  it("clamps prices to the new limits and clears inverted or empty ranges", () => {
    const filters = {
      minPrice: "50",
      maxPrice: "1200",
      minRating: null,
      gender: null,
      availableToday: false,
    };
    expect(clampListingPrices(filters, { minPrice: 400, maxPrice: 900 })).toMatchObject({
      minPrice: "400",
      maxPrice: "900",
    });
    expect(clampListingPrices(filters, { minPrice: null, maxPrice: null })).toMatchObject({
      minPrice: null,
      maxPrice: null,
    });
    expect(
      clampListingPrices(
        { ...filters, minPrice: "800", maxPrice: "500" },
        { minPrice: 400, maxPrice: 900 },
      ),
    ).toMatchObject({ minPrice: null, maxPrice: null });
  });

  it("clears only the listing filters and mode", () => {
    const params = new URLSearchParams("mode=Online&minPrice=400&gender=Male&ref=share");
    const next = clearListingFilters(params);
    expect(next.get("mode")).toBeNull();
    expect(next.get("minPrice")).toBeNull();
    expect(next.get("gender")).toBeNull();
    expect(next.get("ref")).toBe("share");
  });

  it("filters area options by the typed query", () => {
    const options = [
      { id: "", name: "All areas" },
      { id: "a1", name: "Bandra" },
      { id: "a2", name: "Andheri" },
    ];
    expect(filterAreaOptions(options, "Ban", "All areas").map((option) => option.name)).toEqual(["Bandra"]);
    expect(filterAreaOptions(options, "All areas", "All areas")).toEqual(options);
  });

  it("writes filters without touching unrelated params", () => {
    const next = writeListingFilters(new URLSearchParams("mode=Home&ref=share"), {
      minPrice: "400",
      maxPrice: null,
      minRating: "4",
      gender: "Male",
      availableToday: true,
    });
    expect(next.get("mode")).toBe("Home");
    expect(next.get("ref")).toBe("share");
    expect(next.get("minPrice")).toBe("400");
    expect(next.get("availableToday")).toBe("true");
  });
});
