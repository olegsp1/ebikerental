import { useQuery } from '@tanstack/react-query'
import { bikeModelsApi } from '../../api/bikeModels'

export function useBikeModels(enabled = true) {
  return useQuery({
    queryKey: ['bike-models'],
    queryFn: bikeModelsApi.list,
    enabled,
  })
}
