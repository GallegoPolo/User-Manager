import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { StrictMode } from "react";
import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import { Avatar } from "./Avatar";

let created: number;
let revoked: string[];

beforeEach(() => {
  created = 0;
  revoked = [];
  vi.stubGlobal(
    "URL",
    Object.assign(URL, {
      createObjectURL: vi.fn(() => `blob:${++created}`),
      revokeObjectURL: vi.fn((url: string) => revoked.push(url)),
    }),
  );
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

const photo = new Blob([new Uint8Array([1])], { type: "image/webp" });

describe("Avatar", () => {
  it("Avatar_WithoutImage_ShowsInitials", () => {
    render(<Avatar name="Ana Maria Souza" image={null} />);

    expect(screen.getByText("AS")).toBeDefined();
    expect(screen.queryByRole("img")).toBeNull();
  });

  it("Avatar_InStrictMode_ShowsUrlThatIsNotRevoked", () => {
    render(
      <StrictMode>
        <Avatar name="Ana" image={photo} />
      </StrictMode>,
    );

    const src = screen.getByRole("img", { name: "Sua foto de perfil" }).getAttribute("src");
    expect(src).toMatch(/^blob:/);
    expect(revoked).not.toContain(src);
  });

  it("Avatar_Unmount_RevokesEveryCreatedUrl", () => {
    const { unmount } = render(
      <StrictMode>
        <Avatar name="Ana" image={photo} />
      </StrictMode>,
    );

    unmount();

    expect(created).toBeGreaterThan(0);
    expect(revoked).toHaveLength(created);
  });

  it("Avatar_ImageFailsToLoad_ShowsInitials", () => {
    render(<Avatar name="Ana Souza" image={photo} />);

    fireEvent.error(screen.getByRole("img", { name: "Sua foto de perfil" }));

    expect(screen.getByText("AS")).toBeDefined();
  });
});
