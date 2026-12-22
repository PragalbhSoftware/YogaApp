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
