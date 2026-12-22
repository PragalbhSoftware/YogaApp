import { describe, expect, it } from "vitest";
import { bookingFieldLabels, hiddenBookingFieldLabel } from "@/constants/labels";

describe("booking field labels", () => {
  it("uses the pending copy until the booking is accepted", () => {
    expect(hiddenBookingFieldLabel("PendingAccept")).toBe(bookingFieldLabels.sharedOnceAccepted);
    expect(hiddenBookingFieldLabel("Upcoming")).toBe(bookingFieldLabels.sharedOnceAccepted);
  });

  it("uses the terminal copy for declined and cancelled bookings", () => {
    expect(hiddenBookingFieldLabel("Declined")).toBe(bookingFieldLabels.notShared);
    expect(hiddenBookingFieldLabel("Cancelled")).toBe(bookingFieldLabels.notShared);
    expect(bookingFieldLabels.notShared).not.toBe(bookingFieldLabels.sharedOnceAccepted);
  });
});
