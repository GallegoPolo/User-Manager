import type { Me, RenameUserData, User } from "../types/user";
import { apiClient } from "../../../shared/api/apiClient";

export async function getUsers(): Promise<User[]> {
  return apiClient.get<User[]>("/api/users");
}

export async function renameUser(id: string, data: RenameUserData): Promise<void> {
  await apiClient.put<void>(`/api/users/${id}`, data);
}

export async function deleteUser(id: string): Promise<void> {
  await apiClient.delete<void>(`/api/users/${id}`);
}

export async function getMe(): Promise<Me> {
  return apiClient.get<Me>("/api/me");
}

export async function renameMe(data: RenameUserData): Promise<void> {
  await apiClient.put<void>("/api/me", data);
}

export async function uploadMyAvatar(file: File): Promise<void> {
  const body = new FormData();
  body.append("file", file);
  await apiClient.upload<void>("/api/me/avatar", body);
}

export async function deleteMyAvatar(): Promise<void> {
  await apiClient.delete<void>("/api/me/avatar");
}

export async function getMyAvatar(version: string): Promise<Blob> {
  return apiClient.getBlob(`/api/me/avatar?v=${encodeURIComponent(version)}`);
}
