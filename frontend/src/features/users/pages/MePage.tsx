import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useRef, useState, type ChangeEvent } from "react";
import { ApiError, fieldErrorsOf } from "../../../shared/api/apiClient";
import { ConfirmDialog } from "../../../shared/components/ConfirmDialog";
import { LoadError } from "../../../shared/components/LoadError";
import { StatusNotice, type Notice } from "../../../shared/components/StatusNotice";
import { deleteMyAvatar, getMe, renameMe, uploadMyAvatar } from "../api/UserService";
import { Avatar } from "../components/Avatar";
import { UserFormModal } from "../components/UserFormModal";
import { useMyAvatar } from "../hooks/useMyAvatar";

const maxAvatarBytes = 2 * 1024 * 1024;
const acceptedAvatarTypes = "image/png,image/jpeg,image/webp";

function uploadFailureText(error: unknown): string {
  if (error instanceof ApiError && error.status >= 500) return "Não foi possível enviar a foto. Tente de novo.";

  const errors = fieldErrorsOf(error, ["file"]);
  return errors.file ?? errors.general;
}

export function MePage() {
  const queryClient = useQueryClient();
  const fileInput = useRef<HTMLInputElement>(null);
  const [editing, setEditing] = useState(false);
  const [confirmingRemoval, setConfirmingRemoval] = useState(false);
  const [notice, setNotice] = useState<Notice | null>(null);

  const { data: me, isLoading, error } = useQuery({
    queryKey: ["me"],
    queryFn: getMe,
  });
  const avatar = useMyAvatar(me?.avatarVersion ?? null);

  const renameMutation = useMutation({
    mutationFn: renameMe,
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ["me"], exact: true });
      setEditing(false);
    },
  });

  const uploadMutation = useMutation({
    mutationFn: uploadMyAvatar,
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ["me"], exact: true });
      setNotice({ kind: "ok", text: "Foto atualizada.", takeFocus: true });
    },
    onError: (uploadError) => {
      setNotice({ kind: "warn", text: uploadFailureText(uploadError), takeFocus: true });
    },
  });

  const removeMutation = useMutation({
    mutationFn: deleteMyAvatar,
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ["me"], exact: true });
      setConfirmingRemoval(false);
      setNotice({ kind: "ok", text: "Foto removida.", takeFocus: true });
    },
    onError: () => {
      setConfirmingRemoval(false);
      setNotice({ kind: "warn", text: "Não foi possível remover a foto. Tente de novo.", takeFocus: true });
    },
  });

  function choosePhoto(event: ChangeEvent<HTMLInputElement>) {
    const file = event.target.files?.[0];
    event.target.value = "";
    if (!file) return;

    if (file.size > maxAvatarBytes) {
      setNotice({ kind: "warn", text: "A imagem deve ter no máximo 2 MB.", takeFocus: true });
      return;
    }

    setNotice(null);
    uploadMutation.mutate(file);
  }

  return (
    <main className="page">
      <div className="page-header">
        <h1>Minha conta</h1>
        {me && (
          <button type="button" className="button-primary" onClick={() => setEditing(true)}>
            Editar nome
          </button>
        )}
      </div>

      {isLoading && <p className="loading">Carregando...</p>}
      {error && <LoadError error={error} what="sua conta" />}

      {me && (
        <>
          <section className="avatar-panel" aria-label="Foto de perfil">
            <Avatar name={me.name} image={avatar} />
            <div className="avatar-actions">
              <input
                ref={fileInput}
                type="file"
                accept={acceptedAvatarTypes}
                aria-label="Escolher foto"
                className="visually-hidden"
                tabIndex={-1}
                disabled={uploadMutation.isPending}
                onChange={choosePhoto}
              />
              <button
                type="button"
                aria-describedby="avatar-hint"
                onClick={() => fileInput.current?.click()}
                disabled={uploadMutation.isPending}
              >
                {uploadMutation.isPending ? "Enviando..." : "Trocar foto"}
              </button>
              {me.avatarVersion && (
                <button
                  type="button"
                  className="button-danger"
                  onClick={() => {
                    setNotice(null);
                    setConfirmingRemoval(true);
                  }}
                  disabled={uploadMutation.isPending}
                >
                  Remover foto
                </button>
              )}
              <small id="avatar-hint">PNG, JPEG ou WebP, até 2 MB.</small>
            </div>
          </section>

          <StatusNotice notice={notice} />

          <dl className="details">
            <dt>Nome</dt>
            <dd>{me.name}</dd>
            <dt>E-mail</dt>
            <dd>{me.email}</dd>
            <dt>Desde</dt>
            <dd>{new Date(me.createdAt).toLocaleDateString("pt-BR")}</dd>
          </dl>
        </>
      )}

      {editing && me && (
        <UserFormModal
          user={me}
          isSaving={renameMutation.isPending}
          onClose={() => setEditing(false)}
          onSubmit={(data) => renameMutation.mutate(data)}
        />
      )}

      {confirmingRemoval && (
        <ConfirmDialog
          title="Remover foto"
          confirmLabel="Remover"
          pendingLabel="Removendo..."
          isPending={removeMutation.isPending}
          onConfirm={() => removeMutation.mutate()}
          onCancel={() => setConfirmingRemoval(false)}
        >
          <p>Sua foto de perfil será apagada. As iniciais do seu nome aparecem no lugar.</p>
        </ConfirmDialog>
      )}
    </main>
  );
}
