import { describe, expect, it } from "vitest";
import type { BookingRecord } from "@/features/bookings/types";
import { joinMeetHref } from "@/features/bookings/utils/status";

const online: BookingRecord = {
  id: "b1",
  providerId: "p1",
  providerName: "Asha",
  serviceId: "s1",
  serviceTitle: "Session",
  slotId: "slot-1",
  mode: "Online",
  status: "Upcoming",
  amount: 599,
  convenienceFee: 0,
  currency: "INR",
  date: "2099-01-05",
  start: "18:00",
  end: "19:00",
  homeAddress: null,
  landmark: null,
  homeArea: null,
  meetLink: null,
  studioAddress: null,
  otherPartyPhone: null,
  otherPartyEmail: null,
  paymentStatus: "Paid",
  gatewayOrderId: null,
  gatewayPaymentId: null,
  createdAt: "2099-01-01T00:00:00Z",
  hasReviewed: false,
  refundedAmount: 0,
  lateCancelFee: null,
  cancelledBy: null,
  cancelReason: null,
  isTrial: false,
  paidWithCredit: false,
};

describe("join Meet link", () => {
  it("returns no href when meetLink is null", () => {
    expect(joinMeetHref(online)).toBeNull();
    expect(joinMeetHref({ ...online, status: "PendingAccept", meetLink: "https://meet.google.com/abc" })).toBeNull();
  });
});
