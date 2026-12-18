import { useQuery } from '@tanstack/react-query'
import { bikesApi } from '../../api/bikes'

export function useAvailableBikes() {
  return useQuery({
    queryKey: ['bikes', 'available'],
    queryFn: bikesApi.listAvailable,
  })
}

export function useCatalogBikes() {
  return useQuery({
    queryKey: ['bikes', 'catalog'],
    queryFn: bikesApi.listCatalog,
  })
}

export function useBike(id: string | undefined) {
  return useQuery({
    queryKey: ['bikes', 'detail', id],
    queryFn: () => bikesApi.get(id as string),
    enabled: Boolean(id),
  })
}

export function useAdminBikes(enabled = true) {
  return useQuery({
    queryKey: ['bikes', 'admin'],
    queryFn: bikesApi.listAll,
    enabled,
  })
}
