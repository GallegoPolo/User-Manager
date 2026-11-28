import { afterEach, describe, expect, it, vi } from "vitest";
import { ApiError, apiClient, fieldErrorsOf } from "./apiClient";

function respondWith(status: number, body: string, contentType = "application/json") {
  vi.stubGlobal(
    "fetch",
    vi.fn(async () => new Response(body, { status, headers: { "Content-Type": contentType } })),
  );
}

async function errorOf(promise: Promise<unknown>): Promise<ApiError> {
  try {
    await promise;
  } catch (error) {
    if (error instanceof ApiError) return error;
  }
  throw new Error("esperava ApiError");
}

afterEach(() => {
  vi.unstubAllGlobals();
});

describe("apiClient", () => {
  it("ApiError_WithResultArray_HasFieldErrors", async () => {
    respondWith(409, JSON.stringify([{ property: "Email", message: "Já existe um contato com este e-mail na agenda." }]));

    const error = await errorOf(apiClient.post("/api/me/contacts", {}));

    expect(error.status).toBe(409);
    expect(error.errors).toEqual([{ property: "Email", message: "Já existe um contato com este e-mail na agenda." }]);
  });

  it("ApiError_WithErrorResponse_HasFieldErrors", async () => {
    respondWith(409, JSON.stringify({ title: "Conflict", status: 409, errors: [{ property: "Database", message: "A record with this value already exists." }] }));

    const error = await errorOf(apiClient.post("/api/me/contacts", {}));

    expect(error.errors).toEqual([{ property: "Database", message: "A record with this value already exists." }]);
  });

  it("ApiError_WithValidationProblemDictionary_HasFieldErrors", async () => {
    respondWith(400, JSON.stringify({ title: "One or more validation errors occurred.", errors: { "$.name": ["The JSON value could not be converted."] } }));

    const error = await errorOf(apiClient.post("/api/me/contacts", {}));

    expect(error.errors).toEqual([{ property: "name", message: "The JSON value could not be converted." }]);
  });

  it("ApiError_WithNonJsonBody_HasNoFieldErrors", async () => {
    respondWith(502, "<html>Bad Gateway</html>", "text/html");

    const error = await errorOf(apiClient.get("/api/me/contacts"));

    expect(error.status).toBe(502);
    expect(error.errors).toEqual([]);
  });
});

describe("fieldErrorsOf", () => {
  it("FieldErrorsOf_MapsKnownFieldsAndSendsTheRestToGeneral", () => {
    const error = new ApiError(400, "/api/me/contacts", [
      { property: "Name", message: "O nome é obrigatório." },
      { property: "Email", message: "E-mail inválido." },
      { property: "ContactId", message: "Contato não encontrado." },
    ]);

    expect(fieldErrorsOf(error, ["name", "email", "phone"])).toEqual({
      name: "O nome é obrigatório.",
      email: "E-mail inválido.",
      general: "Contato não encontrado.",
    });
  });

  it("FieldErrorsOf_WithoutFieldErrors_ExplainsGenerally", () => {
    expect(fieldErrorsOf(new ApiError(500, "/api/me/contacts", []), ["name"])).toEqual({
      general: "Não foi possível salvar. Tente de novo.",
    });
    expect(fieldErrorsOf(null, ["name"])).toEqual({});
  });
});

function stubFetch(response: Response) {
  const fetchMock = vi.fn<(url: string, init?: RequestInit) => Promise<Response>>(async () => response);
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

describe("apiClient upload and blob", () => {
  it("put_SendsJsonContentTypeAndCsrf", async () => {
    const fetchMock = stubFetch(new Response(null, { status: 204 }));

    await apiClient.put("/api/me", { name: "Ana" });

    const headers = new Headers(fetchMock.mock.calls[0][1]?.headers);
    expect(headers.get("Content-Type")).toBe("application/json");
    expect(headers.get("X-CSRF")).toBe("1");
  });

  it("upload_SendsFormDataWithCsrfAndWithoutContentType", async () => {
    const fetchMock = stubFetch(new Response(null, { status: 204 }));
    const body = new FormData();
    body.append("file", new File(["x"], "foto.png", { type: "image/png" }));

    await apiClient.upload("/api/me/avatar", body);

    const [url, init] = fetchMock.mock.calls[0];
    const headers = new Headers(init?.headers);
    expect(url).toBe("/api/me/avatar");
    expect(init?.method).toBe("PUT");
    expect(init?.body).toBe(body);
    expect(headers.get("X-CSRF")).toBe("1");
    expect(headers.has("Content-Type")).toBe(false);
  });

  it("upload_ServerRejects_ThrowsApiErrorWithFieldErrors", async () => {
    stubFetch(
      new Response(JSON.stringify([{ property: "file", message: "Envie uma imagem PNG, JPEG ou WebP." }]), {
        status: 400,
        headers: { "Content-Type": "application/json" },
      }),
    );

    const upload = apiClient.upload("/api/me/avatar", new FormData());

    await expect(upload).rejects.toEqual(
      expect.objectContaining({ status: 400, errors: [{ property: "file", message: "Envie uma imagem PNG, JPEG ou WebP." }] }),
    );
  });

  it("getBlob_SendsCsrfAndReturnsBody", async () => {
    const fetchMock = stubFetch(new Response(new Uint8Array([1, 2, 3]), { headers: { "Content-Type": "image/webp" } }));

    const blob = await apiClient.getBlob("/api/me/avatar?v=1");

    expect(new Headers(fetchMock.mock.calls[0][1]?.headers).get("X-CSRF")).toBe("1");
    expect(blob.size).toBe(3);
  });

  it("getBlob_NotFound_ThrowsApiError", async () => {
    stubFetch(new Response(null, { status: 404 }));

    await expect(apiClient.getBlob("/api/me/avatar?v=1")).rejects.toBeInstanceOf(ApiError);
  });
});
