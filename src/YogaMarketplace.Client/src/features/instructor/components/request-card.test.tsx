import { render, screen } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import { RequestCard } from "@/features/instructor/components/request-card";
import type { BookingRecord } from "@/features/bookings/types";
import { bookingFieldLabels } from "@/constants/labels";

const pendingHome: BookingRecord = {
  id: "b1",
  providerId: "p1",
  providerName: "Asha",
  serviceId: "s1",
  serviceTitle: "Session",
  slotId: "slot-1",
  mode: "Home",
  status: "PendingAccept",
  amount: 899,
  convenienceFee: 0,
  currency: "INR",
  date: "2099-01-05",
  start: "07:00",
  end: "08:00",
  homeAddress: null,
  landmark: null,
  homeArea: "Bandra",
  meetLink: null,
  studioAddress: null,
  otherPartyPhone: null,
  otherPartyEmail: null,
  paymentStatus: "Paid",
  gatewayOrderId: "order_1",
  gatewayPaymentId: "pay_1",
  createdAt: "2099-01-01T00:00:00Z",
  hasReviewed: false,
  refundedAmount: 0,
  lateCancelFee: null,
  cancelledBy: null,
  cancelReason: null,
  isTrial: false,
  paidWithCredit: false,
};

describe("instructor pending request", () => {
  it("shows the home area and hides the street address", () => {
    render(
      <RequestCard
        booking={pendingHome}
        busy={false}
        onAccept={vi.fn()}
        onDecline={vi.fn()}
        onComplete={vi.fn()}
        onNoShow={vi.fn()}
      />,
    );
    expect(screen.getByText("Bandra")).toBeInTheDocument();
    expect(screen.getByText("Address")).toBeInTheDocument();
    expect(screen.getAllByText(bookingFieldLabels.sharedOnceAccepted).length).toBeGreaterThan(0);
    expect(screen.queryByText("14th Road")).not.toBeInTheDocument();
  });
});
