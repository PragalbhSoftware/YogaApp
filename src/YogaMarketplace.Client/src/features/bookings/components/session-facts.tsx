import { PhoneText } from "@/components/common/phone-text";
import { PriceText } from "@/components/common/price-text";
import { hiddenBookingFieldLabel } from "@/constants/labels";
import type { BookingRecord } from "@/features/bookings/types";
import { bookingDetail, joinMeetHref, paymentStatusLabel } from "@/features/bookings/utils/status";
import { AddressFacts } from "@/features/profile/components/address-facts";
import { formatSlotDay, formatTimeRange12 } from "@/utils/clock";

type SessionFactsProps = {
  booking: BookingRecord;
  /** The customer sees "1 credit" for a credit booking; the instructor sees what they earn. */
  customerView?: boolean;
};

export function SessionFacts({ booking, customerView = false }: SessionFactsProps) {
  const meet = joinMeetHref(booking);
  const hidden = hiddenBookingFieldLabel(booking.status);
  const locationFacts = locationRows(booking, hidden);

  return (
    <div className="space-y-4">
      <dl className="space-y-2 text-sm">
        <div className="flex justify-between gap-3">
          <dt className="text-brand-muted">When</dt>
          <dd className="text-right">
            {formatSlotDay(booking.date)}
            <span className="mt-0.5 block">
              {formatTimeRange12(booking.start, booking.end)}
            </span>
          </dd>
        </div>
        <div className="flex justify-between gap-3">
          <dt className="text-brand-muted">Session</dt>
          <dd>{booking.mode}</dd>
        </div>
        <div className="flex justify-between gap-3">
          <dt className="text-brand-muted">Fee</dt>
          <dd>
            {customerView && booking.paidWithCredit ? "1 credit" : <PriceText amount={Number(booking.amount)} />}
          </dd>
        </div>
        {booking.convenienceFee > 0 ? (
          <div className="flex justify-between gap-3">
            <dt className="text-brand-muted">Convenience fee</dt>
            <dd>
              <PriceText amount={Number(booking.convenienceFee)} />
            </dd>
          </div>
        ) : null}
        <div className="flex justify-between gap-3">
          <dt className="text-brand-muted">Phone</dt>
          <dd className="text-right">
            {booking.otherPartyPhone ? <PhoneText value={booking.otherPartyPhone} /> : hidden}
          </dd>
        </div>
        <div className="flex justify-between gap-3">
          <dt className="text-brand-muted">Email</dt>
          <dd className="text-right">{booking.otherPartyEmail ?? hidden}</dd>
        </div>
      </dl>
      {locationFacts.length > 0 ? <AddressFacts facts={locationFacts} /> : null}
      <p className="text-sm">{bookingDetail(booking)}</p>
      {booking.paymentStatus ? (
        <p className="text-xs text-brand-muted">Payment: {paymentStatusLabel(booking.paymentStatus)}</p>
      ) : null}
      {meet ? (
        <a
          href={meet}
          target="_blank"
          rel="noreferrer"
          className="inline-flex min-h-11 items-center text-sm font-medium text-brand-primary"
        >
          Join the session
        </a>
      ) : null}
    </div>
  );
}

function locationRows(booking: BookingRecord, hidden: string) {
  if (booking.mode === "Studio") {
    return [{ label: "Studio", value: booking.studioAddress ?? hidden }];
  }
  if (booking.mode === "Online") {
    return [{ label: "Meet link", value: booking.meetLink ?? hidden }];
  }
  if (booking.mode !== "Home") return [];

  const rows: { label: string; value: string }[] = [];
  if (booking.homeArea) rows.push({ label: "Area", value: booking.homeArea });
  rows.push({ label: "Address", value: booking.homeAddress ?? hidden });
  rows.push({ label: "Landmark", value: booking.landmark ?? hidden });
  return rows;
}
