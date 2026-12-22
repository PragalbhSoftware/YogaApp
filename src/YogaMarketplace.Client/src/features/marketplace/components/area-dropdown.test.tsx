import { fireEvent, render, screen } from "@testing-library/react";
import { useState } from "react";
import { describe, expect, it, vi } from "vitest";
import { listingLabels } from "@/constants/labels";
import { AreaDropdown } from "@/features/marketplace/components/area-dropdown";
import { filterAreaOptions } from "@/features/marketplace/utils/listing-filters";
import type { Area } from "@/features/marketplace/types";

const areas: Area[] = [
  { id: "a1", cityId: "c1", cityName: "Harbor", stateId: "s1", stateName: "West", pincode: "560001", name: "Bandra" },
  { id: "a2", cityId: "c1", cityName: "Harbor", stateId: "s1", stateName: "West", pincode: "560002", name: "Andheri" },
];

function Harness({ onSelect, onClear }: { onSelect: (name: string) => void; onClear: () => void }) {
  const [open, setOpen] = useState(false);
  const [areaName, setAreaName] = useState<string | null>(null);
  return (
    <AreaDropdown
      areas={areas}
      areaName={areaName}
      open={open}
      onOpenChange={setOpen}
      onSelect={(name) => {
        setAreaName(name);
        onSelect(name);
      }}
      onClear={() => {
        setAreaName(null);
        onClear();
      }}
    />
  );
}

describe("AreaDropdown", () => {
  it("lists the selected city areas, filters as you type, and can clear to all areas", () => {
    const onSelect = vi.fn();
    const onClear = vi.fn();
    render(<Harness onSelect={onSelect} onClear={onClear} />);

    fireEvent.mouseDown(screen.getByRole("combobox", { name: listingLabels.area }));
    expect(screen.getByRole("option", { name: listingLabels.allAreas })).toBeInTheDocument();
    expect(screen.getByRole("option", { name: "Bandra" })).toBeInTheDocument();
    expect(screen.getByRole("option", { name: "Andheri" })).toBeInTheDocument();
    expect(screen.queryByRole("option", { name: "Powai" })).not.toBeInTheDocument();

    const typed = filterAreaOptions(
      [
        { id: "", name: listingLabels.allAreas },
        { id: "a1", name: "Bandra" },
        { id: "a2", name: "Andheri" },
      ],
      "Ban",
      listingLabels.allAreas,
    );
    expect(typed.map((option) => option.name)).toEqual(["Bandra"]);

    fireEvent.click(screen.getByRole("option", { name: "Bandra" }));
    expect(onSelect).toHaveBeenCalledWith("Bandra");

    fireEvent.mouseDown(screen.getByRole("combobox", { name: listingLabels.area }));
    fireEvent.click(screen.getByRole("option", { name: listingLabels.allAreas }));
    expect(onClear).toHaveBeenCalled();
  });

  it("selects an area from the keyboard", () => {
    const onSelect = vi.fn();
    render(<Harness onSelect={onSelect} onClear={vi.fn()} />);

    const input = screen.getByRole("combobox", { name: listingLabels.area });
    fireEvent.mouseDown(input);
    fireEvent.keyDown(input, { key: "ArrowDown" });
    fireEvent.keyDown(input, { key: "ArrowDown" });
    fireEvent.keyDown(input, { key: "Enter" });
    expect(onSelect).toHaveBeenCalled();
  });
});
