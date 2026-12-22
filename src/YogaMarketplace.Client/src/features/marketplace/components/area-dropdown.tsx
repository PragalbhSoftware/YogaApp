import { Autocomplete, TextField } from "@mui/material";
import { listingLabels } from "@/constants/labels";
import type { Area } from "@/features/marketplace/types";
import { filterAreaOptions } from "@/features/marketplace/utils/listing-filters";

type AreaOption = {
  id: string;
  name: string;
};

type AreaDropdownProps = {
  areas: Area[];
  areaName: string | null;
  open: boolean;
  onOpenChange: (open: boolean) => void;
  onSelect: (name: string) => void;
  onClear: () => void;
  inputRef?: (node: HTMLInputElement | null) => void;
};

const allAreas: AreaOption = { id: "", name: listingLabels.allAreas };

export function AreaDropdown({
  areas,
  areaName,
  open,
  onOpenChange,
  onSelect,
  onClear,
  inputRef,
}: AreaDropdownProps) {
  const options: AreaOption[] = [allAreas, ...areas.map((area) => ({ id: area.id, name: area.name }))];
  const value = options.find((option) => option.name === areaName && option.id !== "") ?? allAreas;

  return (
    <Autocomplete
      open={open}
      onOpen={() => onOpenChange(true)}
      onClose={() => onOpenChange(false)}
      options={options}
      value={value}
      autoHighlight
      openOnFocus
      disableClearable={value.id === ""}
      getOptionLabel={(option) => option.name}
      isOptionEqualToValue={(option, current) => option.id === current.id}
      filterOptions={(items, state) => filterAreaOptions(items, state.inputValue, value.name)}
      onChange={(_event, next) => {
        if (!next || next.id === "") onClear();
        else onSelect(next.name);
      }}
      renderInput={(params) => (
        <TextField {...params} label={listingLabels.area} inputRef={inputRef} />
      )}
    />
  );
}
