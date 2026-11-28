import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { cleanup, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { aSession, renderWithProviders } from "../../../test/renderWithProviders";
import type { Me } from "../types/user";
import { MePage } from "./MePage";

let me: Me;
let avatarStatus: number;
let uploadStatus: number;
let uploads: number;
let deleteStatus: number;
let newAvatarGate: Promise<void>;

function json(status: number, body?: unknown) {
  return new Response(body === undefined ? null : JSON.stringify(body), {
    status,
    headers: { "Content-Type": "application/json" },
  });
}

function png(size = 10) {
  return new File([new Uint8Array(size)], "foto.png", { type: "image/png" });
}

beforeEach(() => {
  me = { id: "u1", name: "Ana Souza", email: "ana@user-manager.local", createdAt: "2026-11-20T10:00:00Z", avatarVersion: null };
  avatarStatus = 200;
  uploadStatus = 204;
  uploads = 0;
  deleteStatus = 204;
  newAvatarGate = Promise.resolve();

  vi.stubGlobal("URL", Object.assign(URL, { createObjectURL: vi.fn(() => "blob:avatar"), revokeObjectURL: vi.fn() }));
  vi.stubGlobal(
    "fetch",
    vi.fn(async (url: string, init?: RequestInit) => {
      if (url === "/api/me/avatar" && init?.method === "PUT") {
        uploads++;
        if (uploadStatus >= 500) return json(uploadStatus, { errors: [{ property: "General", message: "An unexpected error occurred." }] });
        if (uploadStatus !== 204) return json(uploadStatus, [{ property: "file", message: "Envie uma imagem PNG, JPEG ou WebP." }]);
        me = { ...me, avatarVersion: `v${uploads}` };
        return json(204);
      }
      if (url === "/api/me/avatar" && init?.method === "DELETE") {
        if (deleteStatus !== 204) return json(deleteStatus);
        me = { ...me, avatarVersion: null };
        return json(204);
      }
      if (url.startsWith("/api/me/avatar?v=")) {
        if (url !== "/api/me/avatar?v=abc") await newAvatarGate;
        return avatarStatus === 200
          ? new Response(new Uint8Array([1]), { headers: { "Content-Type": "image/webp" } })
          : json(avatarStatus);
      }
      return json(200, me);
    }),
  );
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

function renderPage() {
  renderWithProviders(<MePage />, { session: aSession(), route: "/me" });
}

describe("MePage avatar", () => {
  it("MePage_WithoutAvatar_ShowsInitials", async () => {
    renderPage();

    expect(await screen.findByText("AS")).toBeDefined();
    expect(screen.queryByRole("img", { name: "Sua foto de perfil" })).toBeNull();
    expect(screen.queryByRole("button", { name: "Remover foto" })).toBeNull();
  });

  it("MePage_WithAvatar_ShowsImage", async () => {
    me.avatarVersion = "abc";
    renderPage();

    const image = await screen.findByRole("img", { name: "Sua foto de perfil" });
    expect(image.getAttribute("src")).toBe("blob:avatar");
    expect(vi.mocked(fetch)).toHaveBeenCalledWith("/api/me/avatar?v=abc", expect.anything());
  });

  it("MePage_AvatarFails_ShowsInitials", async () => {
    me.avatarVersion = "abc";
    avatarStatus = 500;
    renderPage();

    await waitFor(() => expect(vi.mocked(fetch)).toHaveBeenCalledWith("/api/me/avatar?v=abc", expect.anything()));
    await screen.findByRole("button", { name: "Remover foto" });
    await new Promise((resolve) => setTimeout(resolve, 50));
    expect(screen.getByText("AS")).toBeDefined();
    expect(screen.queryByRole("img", { name: "Sua foto de perfil" })).toBeNull();
  });

  it("MePage_ChoosesFile_UploadsAndShowsSuccess", async () => {
    renderPage();
    await screen.findByText("AS");

    await userEvent.upload(screen.getByLabelText("Escolher foto"), png());

    expect((await screen.findByRole("status")).textContent).toBe("Foto atualizada.");
    expect(await screen.findByRole("img", { name: "Sua foto de perfil" })).toBeDefined();
  });

  it("MePage_FileTooLarge_ShowsMessageWithoutUploading", async () => {
    renderPage();
    await screen.findByText("AS");

    await userEvent.upload(screen.getByLabelText("Escolher foto"), png(2 * 1024 * 1024 + 1));

    expect((await screen.findByRole("status")).textContent).toBe("A imagem deve ter no máximo 2 MB.");
    expect(uploads).toBe(0);
  });

  it("MePage_ServerRejects_ShowsFileError", async () => {
    uploadStatus = 400;
    renderPage();
    await screen.findByText("AS");

    await userEvent.upload(screen.getByLabelText("Escolher foto"), png());

    expect((await screen.findByRole("status")).textContent).toBe("Envie uma imagem PNG, JPEG ou WebP.");
  });

  it("MePage_SameFileTwice_UploadsTwice", async () => {
    renderPage();
    await screen.findByText("AS");
    const file = png();
    const input = screen.getByLabelText("Escolher foto");

    await userEvent.upload(input, file);
    await screen.findByRole("status");
    await userEvent.upload(input, file);

    await waitFor(() => expect(uploads).toBe(2));
  });

  it("MePage_RemovePhoto_AsksConfirmationThenDeletes", async () => {
    me.avatarVersion = "abc";
    renderPage();
    await screen.findByRole("img", { name: "Sua foto de perfil" });

    await userEvent.click(screen.getByRole("button", { name: "Remover foto" }));
    const dialog = screen.getByRole("dialog", { name: "Remover foto" });
    await userEvent.click(within(dialog).getByRole("button", { name: "Remover" }));

    expect((await screen.findByRole("status")).textContent).toBe("Foto removida.");
    expect(await screen.findByText("AS")).toBeDefined();
    expect(screen.queryByRole("dialog")).toBeNull();
  });
});

describe("MePage avatar flow", () => {
  it("MePage_ReplacingPhoto_KeepsPreviousPhotoUntilNewOneArrives", async () => {
    me.avatarVersion = "abc";
    let release!: () => void;
    newAvatarGate = new Promise((resolve) => (release = resolve));
    renderPage();
    await screen.findByRole("img", { name: "Sua foto de perfil" });

    await userEvent.upload(screen.getByLabelText("Escolher foto"), png());
    await screen.findByRole("status");

    expect(screen.getByRole("img", { name: "Sua foto de perfil" })).toBeDefined();
    expect(screen.queryByText("AS")).toBeNull();
    release();
  });

  it("MePage_UploadFinishes_MovesFocusToNotice", async () => {
    renderPage();
    await screen.findByText("AS");

    await userEvent.upload(screen.getByLabelText("Escolher foto"), png());

    const notice = await screen.findByRole("status");
    await waitFor(() => expect(document.activeElement).toBe(notice));
  });

  it("MePage_FileTooLarge_MovesFocusToNotice", async () => {
    renderPage();
    await screen.findByText("AS");

    await userEvent.upload(screen.getByLabelText("Escolher foto"), png(2 * 1024 * 1024 + 1));

    const notice = await screen.findByRole("status");
    await waitFor(() => expect(document.activeElement).toBe(notice));
  });

  it("MePage_RemoveFails_ShowsWarningAndClosesDialog", async () => {
    me.avatarVersion = "abc";
    deleteStatus = 500;
    renderPage();
    await screen.findByRole("img", { name: "Sua foto de perfil" });

    await userEvent.click(screen.getByRole("button", { name: "Remover foto" }));
    await userEvent.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Remover" }));

    expect((await screen.findByRole("status")).textContent).toBe("Não foi possível remover a foto. Tente de novo.");
    expect(screen.queryByRole("dialog")).toBeNull();
    expect(screen.getByRole("img", { name: "Sua foto de perfil" })).toBeDefined();
  });

  it("MePage_CancelRemoval_DoesNotDelete", async () => {
    me.avatarVersion = "abc";
    renderPage();
    await screen.findByRole("img", { name: "Sua foto de perfil" });

    await userEvent.click(screen.getByRole("button", { name: "Remover foto" }));
    await userEvent.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Cancelar" }));

    expect(screen.queryByRole("dialog")).toBeNull();
    expect(vi.mocked(fetch).mock.calls.some(([, init]) => init?.method === "DELETE")).toBe(false);
  });

  it("MePage_OpeningRemoval_ClearsPreviousNotice", async () => {
    me.avatarVersion = "abc";
    renderPage();
    await screen.findByRole("img", { name: "Sua foto de perfil" });
    await userEvent.upload(screen.getByLabelText("Escolher foto"), png());
    await screen.findByRole("status");

    await userEvent.click(screen.getByRole("button", { name: "Remover foto" }));

    expect(screen.queryByRole("status")).toBeNull();
  });

  it("MePage_TrocarFoto_IsDescribedByFormatHint", async () => {
    renderPage();

    const button = await screen.findByRole("button", { name: "Trocar foto" });

    expect(button.getAttribute("aria-describedby")).toBeTruthy();
    expect(document.getElementById(button.getAttribute("aria-describedby")!)?.textContent).toBe("PNG, JPEG ou WebP, até 2 MB.");
  });
});

describe("MePage avatar server failure", () => {
  it("MePage_UploadServerError_ShowsPortugueseMessage", async () => {
    uploadStatus = 500;
    renderPage();
    await screen.findByText("AS");

    await userEvent.upload(screen.getByLabelText("Escolher foto"), png());

    expect((await screen.findByRole("status")).textContent).toBe("Não foi possível enviar a foto. Tente de novo.");
  });
});
