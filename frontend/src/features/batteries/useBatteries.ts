import { useQuery } from '@tanstack/react-query'
import { batteriesApi } from '../../api/batteries'

export function useAdminBatteries(enabled = true) {
  return useQuery({
    queryKey: ['batteries', 'admin'],
    queryFn: () => batteriesApi.list(false),
    enabled,
  })
}

export function useActiveBatteries(enabled = true) {
  return useQuery({
    queryKey: ['batteries', 'active'],
    queryFn: () => batteriesApi.list(true),
    enabled,
  })
}
