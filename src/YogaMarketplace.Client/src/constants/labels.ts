/**
 * Copy for booking fields the API hides until accept. Keep these strings here so
 * every screen swaps the same sentence.
 */
export const bookingFieldLabels = {
  sharedOnceAccepted: "Shared once the booking is accepted",
  notShared: "Not shared for this booking",
} as const;

export function hiddenBookingFieldLabel(status: string) {
  if (status === "Declined" || status === "Cancelled") return bookingFieldLabels.notShared;
  return bookingFieldLabels.sharedOnceAccepted;
}

/** Listing controls. Keep these strings here so the dropdown and filter bar stay generic. */
export const listingLabels = {
  area: "Area",
  allAreas: "All areas",
  filters: "Filters",
  clearFilters: "Clear filters",
  price: "Price",
  minRating: "Minimum rating",
  anyRating: "Any rating",
  gender: "Instructor gender",
  anyGender: "Any",
  female: "Female",
  male: "Male",
  other: "Other",
  availableToday: "Available today",
  applyFilters: "Show results",
} as const;
