import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api, ApiError, type Me } from './api.ts';

export const queryOptions = {
  // Ett nej från servern blir inte ett ja för att man frågar igen. Nätverksfel provas en gång till.
  retry: (failures: number, error: Error) => failures < 1 && !(error instanceof ApiError && error.status >= 400 && error.status < 500),
  staleTime: 10_000,
};

export const useMe = () => useQuery({ queryKey: ['me'], queryFn: api.me, staleTime: Infinity });

/** Byter vem man är inloggad som. Allt som hämtats för den förra personen slängs. */
export function useSignIn<T>(action: (input: T) => Promise<void>) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: async (input: T) => {
      await action(input);
      return api.me();
    },
    onSuccess: (me: Me | null) => {
      client.removeQueries({ predicate: (q) => q.queryKey[0] !== 'me' && !q.isActive() });
      client.setQueryData(['me'], me);
      return client.invalidateQueries({ predicate: (q) => q.queryKey[0] !== 'me' });
    },
  });
}
