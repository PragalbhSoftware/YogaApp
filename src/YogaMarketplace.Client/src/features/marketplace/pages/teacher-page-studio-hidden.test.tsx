import { render, screen, waitFor } from "@testing-library/react";
import { MemoryRouter, Route, Routes } from "react-router-dom";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { TeacherPage } from "@/features/marketplace/pages/teacher-page";
import { bookingFieldLabels } from "@/constants/labels";
import { useCityStore } from "@/stores/city-store";

vi.mock("@/features/marketplace/hooks/use-instructors", () => ({
  useInstructor: () => ({
    data: {
      id: "p1",
      displayName: "Asha",
      bio: null,
      age: null,
      area: "Bandra",
      city: "Harbor",
      cityId: "c1",
      status: "Verified",
      modes: [
        { mode: "Studio", rate: 749 },
        { mode: "Online", rate: 499 },
      ],
      studioAddress: "Lotus Studio, secret lane",
      ratingAverage: null,
      reviewCount: 0,
      areaOpen: true,
      photoUrls: [],
      introVideoId: null,
      certificates: [],
      isVerified: true,
      trial: null,
    },
    isLoading: false,
    isError: false,
    error: null,
    refetch: vi.fn(),
  }),
  useInstructorReviews: () => ({
    data: [],
    isLoading: false,
    isError: false,
    error: null,
    refetch: vi.fn(),
  }),
}));

vi.mock("@/features/marketplace/components/availability-section", () => ({
  AvailabilitySection: () => <div>Availability</div>,
}));
vi.mock("@/features/marketplace/components/instructor-gallery", () => ({
  InstructorGallery: () => null,
}));
vi.mock("@/features/marketplace/components/instructor-about", () => ({
  InstructorAbout: () => null,
}));
vi.mock("@/features/marketplace/components/intro-video", () => ({
  IntroVideo: () => null,
}));
vi.mock("@/features/marketplace/components/instructor-credentials", () => ({
  InstructorCredentials: () => null,
}));
vi.mock("@/features/marketplace/components/review-list", () => ({
  ReviewList: () => null,
}));

describe("teacher page studio address", () => {
  beforeEach(() => {
    useCityStore.getState().setCityId("c1");
  });

  it("does not render a studio address from an old payload", async () => {
    render(
      <MemoryRouter initialEntries={["/teachers/p1"]}>
        <Routes>
          <Route path="/teachers/:id" element={<TeacherPage />} />
        </Routes>
      </MemoryRouter>,
    );
    await waitFor(() => expect(screen.getByText("Asha")).toBeInTheDocument());
    expect(screen.getByText("Bandra")).toBeInTheDocument();
    expect(screen.queryByText("Lotus Studio, secret lane")).not.toBeInTheDocument();
    expect(screen.queryByText(bookingFieldLabels.sharedOnceAccepted)).not.toBeInTheDocument();
  });
});
