import { keepPreviousData, skipToken, useQuery } from "@tanstack/react-query";
import { getMyAvatar } from "../api/UserService";

export function useMyAvatar(version: string | null): Blob | null {
  const { data } = useQuery({
    queryKey: ["me", "avatar", version],
    queryFn: version ? () => getMyAvatar(version) : skipToken,
    staleTime: Infinity,
    placeholderData: keepPreviousData,
  });

  return version === null ? null : (data ?? null);
}
