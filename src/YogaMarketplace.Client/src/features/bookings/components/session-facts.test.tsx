import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { SessionFacts } from "@/features/bookings/components/session-facts";
import type { BookingRecord } from "@/features/bookings/types";
import { bookingFieldLabels } from "@/constants/labels";

function booking(overrides: Partial<BookingRecord> = {}): BookingRecord {
  return {
    id: "b1",
    providerId: "p1",
    providerName: "Asha",
    serviceId: "s1",
    serviceTitle: "Session",
    slotId: "slot-1",
    mode: "Studio",
    status: "PendingAccept",
    amount: 749,
    convenienceFee: 0,
    currency: "INR",
    date: "2099-01-05",
    start: "10:00",
    end: "11:00",
    homeAddress: null,
    landmark: null,
    homeArea: null,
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
    ...overrides,
  };
}

describe("session facts hidden fields", () => {
  it("shows the pending placeholder for a hidden studio address, phone and email", () => {
    render(<SessionFacts booking={booking()} />);
    expect(screen.getAllByText("Studio").length).toBeGreaterThan(0);
    expect(screen.getAllByText(bookingFieldLabels.sharedOnceAccepted).length).toBeGreaterThanOrEqual(3);
    expect(screen.queryByText("Meet link")).not.toBeInTheDocument();
    expect(screen.queryByText("Address")).not.toBeInTheDocument();
    expect(screen.queryByText("Landmark")).not.toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Join the session" })).not.toBeInTheDocument();
  });

  it("shows the pending placeholder for a hidden Meet link and no Join button", () => {
    render(<SessionFacts booking={booking({ mode: "Online" })} />);
    expect(screen.getByText("Meet link")).toBeInTheDocument();
    expect(screen.getAllByText(bookingFieldLabels.sharedOnceAccepted).length).toBeGreaterThanOrEqual(3);
    expect(screen.queryByText("Studio")).not.toBeInTheDocument();
    expect(screen.queryByText("Address")).not.toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Join the session" })).not.toBeInTheDocument();
  });

  it("shows area only and placeholders for a pending instructor home visit", () => {
    render(
      <SessionFacts
        booking={booking({
          mode: "Home",
          homeArea: "Bandra",
          homeAddress: null,
          landmark: null,
        })}
      />,
    );
    expect(screen.getByText("Bandra")).toBeInTheDocument();
    expect(screen.getByText("Address")).toBeInTheDocument();
    expect(screen.getByText("Landmark")).toBeInTheDocument();
    expect(screen.getAllByText(bookingFieldLabels.sharedOnceAccepted).length).toBeGreaterThanOrEqual(4);
    expect(screen.queryByText("Studio")).not.toBeInTheDocument();
    expect(screen.queryByText("Meet link")).not.toBeInTheDocument();
  });

  it("uses the terminal placeholder after decline or cancel, including cancel after accept", () => {
    const { rerender } = render(<SessionFacts booking={booking({ status: "Declined" })} />);
    expect(screen.getAllByText(bookingFieldLabels.notShared).length).toBeGreaterThan(0);
    expect(screen.queryByText(bookingFieldLabels.sharedOnceAccepted)).not.toBeInTheDocument();

    rerender(<SessionFacts booking={booking({ status: "Cancelled", mode: "Online" })} />);
    expect(screen.getAllByText(bookingFieldLabels.notShared).length).toBeGreaterThan(0);
    expect(screen.queryByText(bookingFieldLabels.sharedOnceAccepted)).not.toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Join the session" })).not.toBeInTheDocument();
  });

  it("shows Meet, studio, phone, email and the full home address when the API returns them", () => {
    const { rerender } = render(
      <SessionFacts
        booking={booking({
          status: "Upcoming",
          studioAddress: "Lotus Studio",
          otherPartyPhone: "+919876543210",
          otherPartyEmail: "instructor@example.com",
        })}
      />,
    );
    expect(screen.getByText("Lotus Studio")).toBeInTheDocument();
    expect(screen.getByText("+91 98765 43210")).toBeInTheDocument();
    expect(screen.getByText("instructor@example.com")).toBeInTheDocument();
    expect(screen.queryByText(bookingFieldLabels.sharedOnceAccepted)).not.toBeInTheDocument();

    rerender(
      <SessionFacts
        booking={booking({
          mode: "Online",
          status: "Upcoming",
          meetLink: "https://meet.google.com/abc-defg-hij",
          otherPartyPhone: "+919876543210",
          otherPartyEmail: "instructor@example.com",
        })}
      />,
    );
    expect(screen.getByRole("link", { name: "Join the session" })).toHaveAttribute(
      "href",
      "https://meet.google.com/abc-defg-hij",
    );

    rerender(
      <SessionFacts
        booking={booking({
          mode: "Home",
          status: "Upcoming",
          homeArea: "Bandra",
          homeAddress: "14th Road, Bandra West",
          landmark: "Near the station",
          otherPartyPhone: "+919800011122",
          otherPartyEmail: "customer@example.com",
        })}
      />,
    );
    expect(screen.getByText("14th Road, Bandra West")).toBeInTheDocument();
    expect(screen.getByText("Near the station")).toBeInTheDocument();
    expect(screen.getByText("customer@example.com")).toBeInTheDocument();
  });
});
