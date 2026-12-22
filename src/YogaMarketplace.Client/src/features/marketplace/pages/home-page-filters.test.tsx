import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { MemoryRouter, useSearchParams } from "react-router-dom";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { listingLabels } from "@/constants/labels";
import { catalogApi } from "@/features/marketplace/api/catalog-api";
import { instructorsApi } from "@/features/marketplace/api/instructors-api";
import { HomePage } from "@/features/marketplace/pages/home-page";
import { ApiError } from "@/services/http/api-error";
import { useAreaStore } from "@/stores/area-store";
import { useCityStore } from "@/stores/city-store";

vi.mock("@/features/marketplace/api/catalog-api", () => ({
  catalogApi: {
    cities: vi.fn(),
    areas: vi.fn(),
    priceRange: vi.fn(),
    banner: vi.fn(),
  },
}));

vi.mock("@/features/marketplace/api/instructors-api", () => ({
  instructorsApi: { browse: vi.fn() },
}));

vi.mock("@/features/marketplace/hooks/use-closed-area-reset", () => ({
  useClosedAreaReset: () => undefined,
}));

function SearchProbe() {
  const [params] = useSearchParams();
  return <output data-testid="search">{params.toString()}</output>;
}

function renderHome(path = "/") {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <QueryClientProvider client={client}>
      <MemoryRouter initialEntries={[path]}>
        <HomePage />
        <SearchProbe />
      </MemoryRouter>
    </QueryClientProvider>,
  );
}

const instructor = {
  id: "p1",
  displayName: "Asha",
  bio: null,
  area: "Bandra",
  city: "Harbor",
  status: "Verified",
  modes: [{ mode: "Home", rate: 500 }],
  ratingAverage: 4.5,
  reviewCount: 2,
  isVerified: true,
  isOutOfCity: false,
};

describe("home listing filters", () => {
  beforeEach(() => {
    useCityStore.getState().setCityId("c1");
    useAreaStore.getState().clearArea();
    vi.mocked(catalogApi.cities).mockResolvedValue([
      { id: "c1", name: "Harbor", stateId: "s1", slug: "h", displayOrder: 1 },
      { id: "c2", name: "Ridge", stateId: "s1", slug: "r", displayOrder: 2 },
    ]);
    vi.mocked(catalogApi.areas).mockResolvedValue([
      { id: "a1", cityId: "c1", cityName: "Harbor", stateId: "s1", stateName: "West", pincode: "560001", name: "Bandra" },
      { id: "a2", cityId: "c1", cityName: "Harbor", stateId: "s1", stateName: "West", pincode: "560002", name: "Andheri" },
    ]);
    vi.mocked(catalogApi.priceRange).mockResolvedValue({ minPrice: 400, maxPrice: 900 });
    vi.mocked(catalogApi.banner).mockResolvedValue({ title: null, subtitle: null, offer: null });
    vi.mocked(instructorsApi.browse).mockResolvedValue([instructor]);
  });

  it("restores a shared URL, keeps the receiver city and area, and clamps price", async () => {
    useAreaStore.getState().setArea("Andheri");
    renderHome("/?mode=Online&minPrice=50&maxPrice=80&minRating=4&gender=Female&availableToday=true&ref=share");

    expect(await screen.findByText("Asha")).toBeInTheDocument();
    expect(useCityStore.getState().cityId).toBe("c1");
    expect(useAreaStore.getState().areaName).toBe("Andheri");
    await waitFor(() => expect(screen.getByTestId("search").textContent).toContain("minPrice=400"));
    expect(screen.getByTestId("search").textContent).toContain("maxPrice=400");
    expect(screen.getByTestId("search").textContent).toContain("ref=share");
    expect(screen.getByTestId("search").textContent).not.toContain("city");
    expect(screen.getByTestId("search").textContent).not.toContain("area");
    await waitFor(() =>
      expect(instructorsApi.browse).toHaveBeenCalledWith(
        "c1",
        "a2",
        "Online",
        1,
        undefined,
        expect.objectContaining({ minRating: "4", gender: "Female", availableToday: true }),
      ),
    );
  });

  it("writes each filter to the URL and the browse request", async () => {
    renderHome("/");
    expect(await screen.findByText("Asha")).toBeInTheDocument();

    fireEvent.mouseDown(screen.getByRole("combobox", { name: listingLabels.minRating }));
    fireEvent.click(screen.getByRole("option", { name: "4+" }));
    await waitFor(() => expect(screen.getByTestId("search").textContent).toContain("minRating=4"));

    fireEvent.mouseDown(screen.getByRole("combobox", { name: listingLabels.gender }));
    fireEvent.click(screen.getByRole("option", { name: listingLabels.male }));
    await waitFor(() => expect(screen.getByTestId("search").textContent).toContain("gender=Male"));

    fireEvent.click(screen.getByRole("button", { name: listingLabels.availableToday }));
    await waitFor(() => expect(screen.getByTestId("search").textContent).toContain("availableToday=true"));

    await waitFor(() =>
      expect(instructorsApi.browse).toHaveBeenCalledWith(
        "c1",
        null,
        "",
        1,
        undefined,
        expect.objectContaining({ minRating: "4", gender: "Male", availableToday: true }),
      ),
    );
  });

  it("clears filters and mode without touching city, area, or unrelated params", async () => {
    useAreaStore.getState().setArea("Bandra");
    renderHome("/?mode=Online&minPrice=400&maxPrice=900&minRating=4&gender=Male&availableToday=true&ref=share");
    expect(await screen.findByText("Asha")).toBeInTheDocument();

    fireEvent.click(screen.getByRole("button", { name: listingLabels.clearFilters }));
    await waitFor(() => expect(screen.getByTestId("search").textContent).toBe("ref=share"));
    expect(useCityStore.getState().cityId).toBe("c1");
    expect(useAreaStore.getState().areaName).toBe("Bandra");
  });

  it("does not clear city or area when browse returns filter_invalid", async () => {
    useAreaStore.getState().setArea("Bandra");
    vi.mocked(instructorsApi.browse).mockRejectedValue(
      new ApiError("minPrice cannot be negative.", 400, false, undefined, "filter_invalid"),
    );
    renderHome("/?minPrice=400");
    expect(await screen.findByRole("alert")).toBeInTheDocument();
    expect(useCityStore.getState().cityId).toBe("c1");
    expect(useAreaStore.getState().areaName).toBe("Bandra");
  });

  it("hides the price control when limits are missing or a single price", async () => {
    vi.mocked(catalogApi.priceRange).mockResolvedValue({ minPrice: 500, maxPrice: 500 });
    renderHome("/");
    expect(await screen.findByText("Asha")).toBeInTheDocument();
    expect(screen.queryByText(listingLabels.price)).not.toBeInTheDocument();
  });

  it("hides the price control when the API returns null limits", async () => {
    vi.mocked(catalogApi.priceRange).mockResolvedValue({ minPrice: null, maxPrice: null });
    renderHome("/?minPrice=400&maxPrice=900");
    expect(await screen.findByText("Asha")).toBeInTheDocument();
    expect(screen.queryByText(listingLabels.price)).not.toBeInTheDocument();
    await waitFor(() => expect(screen.getByTestId("search").textContent).not.toContain("minPrice"));
    expect(screen.getByTestId("search").textContent).not.toContain("maxPrice");
  });

  it("drops invalid URL filter values", async () => {
    renderHome("/?minPrice=-1&minRating=9&gender=Unknown&availableToday=yes&ref=share");
    expect(await screen.findByText("Asha")).toBeInTheDocument();
    await waitFor(() => expect(screen.getByTestId("search").textContent).toBe("ref=share"));
  });

  it("refetches price limits when the mode or city changes and clamps the URL", async () => {
    vi.mocked(catalogApi.priceRange).mockImplementation(async (cityId, mode) => {
      if (cityId === "c2") return { minPrice: 100, maxPrice: 200 };
      if (mode === "Online") return { minPrice: 300, maxPrice: 500 };
      return { minPrice: 400, maxPrice: 900 };
    });
    renderHome("/?minPrice=400&maxPrice=900");
    expect(await screen.findByText("Asha")).toBeInTheDocument();
    expect(await screen.findByText(listingLabels.price)).toBeInTheDocument();

    fireEvent.click(screen.getByRole("button", { name: "Online" }));
    await waitFor(() => expect(catalogApi.priceRange).toHaveBeenCalledWith("c1", "Online"));
    await waitFor(() => expect(screen.getByTestId("search").textContent).toContain("maxPrice=500"));
    expect(screen.getByTestId("search").textContent).toContain("minPrice=400");

    useCityStore.getState().setCityId("c2");
    await waitFor(() => expect(catalogApi.priceRange).toHaveBeenCalledWith("c2", "Online"));
    await waitFor(() => expect(screen.getByTestId("search").textContent).toContain("minPrice=200"));
    expect(screen.getByTestId("search").textContent).toContain("maxPrice=200");
    expect(useCityStore.getState().cityId).toBe("c2");
    expect(screen.getByTestId("search").textContent).not.toContain("city");
  });

  it("does not show load more or contact details on the listing", async () => {
    renderHome("/");
    expect(await screen.findByText("Asha")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /load more/i })).not.toBeInTheDocument();
    expect(screen.queryByText(/studio address/i)).not.toBeInTheDocument();
    expect(screen.queryByText(/meet\.google/i)).not.toBeInTheDocument();
    expect(screen.queryByText(/\+91/)).not.toBeInTheDocument();
    expect(screen.queryByText(/@example\./i)).not.toBeInTheDocument();
  });

  it("choosing an area updates the store and never writes city or area into the URL", async () => {
    renderHome("/?ref=share");
    expect(await screen.findByText("Asha")).toBeInTheDocument();
    fireEvent.mouseDown(screen.getByRole("combobox", { name: listingLabels.area }));
    fireEvent.click(await screen.findByRole("option", { name: "Bandra" }));
    await waitFor(() => expect(useAreaStore.getState().areaName).toBe("Bandra"));
    expect(screen.getByTestId("search").textContent).toBe("ref=share");
  });
});
