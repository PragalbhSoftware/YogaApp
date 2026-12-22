import { useState } from "react";
import {
  Button,
  Chip,
  Drawer,
  FormControl,
  InputLabel,
  MenuItem,
  Select,
  Slider,
  Stack,
  useMediaQuery,
  useTheme,
} from "@mui/material";
import { listingLabels } from "@/constants/labels";
import type { SessionModeFilter } from "@/constants/catalog";
import { ModeFilter } from "@/features/marketplace/components/mode-filter";
import type { PriceRange } from "@/features/marketplace/types";
import {
  listingGenders,
  type ListingFilters,
  type ListingGender,
} from "@/features/marketplace/utils/listing-filters";

type ListingFilterBarProps = {
  mode: SessionModeFilter;
  filters: ListingFilters;
  priceRange: PriceRange | undefined;
  onModeChange: (mode: SessionModeFilter) => void;
  onFiltersChange: (filters: ListingFilters) => void;
  onClear: () => void;
};

const ratingOptions = ["", "3", "4", "4.5", "5"];

function priceControlVisible(range: PriceRange | undefined) {
  return range?.minPrice != null && range.maxPrice != null && range.minPrice !== range.maxPrice;
}

function FilterControls({
  mode,
  filters,
  priceRange,
  onModeChange,
  onFiltersChange,
  onClear,
}: ListingFilterBarProps) {
  const showPrice = priceControlVisible(priceRange);
  const sliderMin = priceRange?.minPrice ?? 0;
  const sliderMax = priceRange?.maxPrice ?? 0;
  const sliderValue: [number, number] = [
    filters.minPrice != null ? Number(filters.minPrice) : sliderMin,
    filters.maxPrice != null ? Number(filters.maxPrice) : sliderMax,
  ];

  return (
    <Stack spacing={2}>
      <ModeFilter value={mode} onChange={onModeChange} />
      {showPrice ? (
        <div>
          <p className="mb-2 text-sm text-brand-muted">{listingLabels.price}</p>
          <Slider
            value={sliderValue}
            min={sliderMin}
            max={sliderMax}
            onChange={(_event, value) => {
              const [minPrice, maxPrice] = value as number[];
              onFiltersChange({
                ...filters,
                minPrice: String(minPrice),
                maxPrice: String(maxPrice),
              });
            }}
            valueLabelDisplay="auto"
            aria-label={listingLabels.price}
          />
        </div>
      ) : null}
      <FormControl size="small" fullWidth>
        <InputLabel id="listing-min-rating">{listingLabels.minRating}</InputLabel>
        <Select
          labelId="listing-min-rating"
          label={listingLabels.minRating}
          value={filters.minRating ?? ""}
          onChange={(event) =>
            onFiltersChange({ ...filters, minRating: event.target.value ? String(event.target.value) : null })
          }
        >
          {ratingOptions.map((option) => (
            <MenuItem key={option || "any"} value={option}>
              {option ? `${option}+` : listingLabels.anyRating}
            </MenuItem>
          ))}
        </Select>
      </FormControl>
      <FormControl size="small" fullWidth>
        <InputLabel id="listing-gender">{listingLabels.gender}</InputLabel>
        <Select
          labelId="listing-gender"
          label={listingLabels.gender}
          value={filters.gender ?? ""}
          onChange={(event) =>
            onFiltersChange({
              ...filters,
              gender: event.target.value ? (event.target.value as ListingGender) : null,
            })
          }
        >
          <MenuItem value="">{listingLabels.anyGender}</MenuItem>
          {listingGenders.map((gender) => (
            <MenuItem key={gender} value={gender}>
              {gender === "Female" ? listingLabels.female : gender === "Male" ? listingLabels.male : listingLabels.other}
            </MenuItem>
          ))}
        </Select>
      </FormControl>
      <Chip
        label={listingLabels.availableToday}
        clickable
        aria-pressed={filters.availableToday}
        color={filters.availableToday ? "primary" : "default"}
        variant={filters.availableToday ? "filled" : "outlined"}
        onClick={() => onFiltersChange({ ...filters, availableToday: !filters.availableToday })}
        sx={{ alignSelf: "flex-start", fontWeight: 600 }}
      />
      <Button onClick={onClear} variant="text">
        {listingLabels.clearFilters}
      </Button>
    </Stack>
  );
}

export function ListingFilterBar(props: ListingFilterBarProps) {
  const theme = useTheme();
  const desktop = useMediaQuery(theme.breakpoints.up("sm"));
  const [open, setOpen] = useState(false);

  if (desktop) {
    return (
      <div className="rounded-3xl bg-brand-surface p-4 shadow-[0_8px_24px_rgba(37,49,39,0.04)]">
        <FilterControls {...props} />
      </div>
    );
  }

  return (
    <>
      <ModeFilter value={props.mode} onChange={props.onModeChange} />
      <Button variant="outlined" onClick={() => setOpen(true)}>
        {listingLabels.filters}
      </Button>
      <Drawer anchor="bottom" open={open} onClose={() => setOpen(false)}>
        <div className="px-4 py-5">
          <FilterControls {...props} />
          <Button fullWidth variant="contained" onClick={() => setOpen(false)} sx={{ mt: 2 }}>
            {listingLabels.applyFilters}
          </Button>
        </div>
      </Drawer>
    </>
  );
}
