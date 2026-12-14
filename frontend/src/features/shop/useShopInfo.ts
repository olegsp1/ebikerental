import { useQuery } from '@tanstack/react-query'
import { shopApi } from '../../api/shop'

export function useShopInfo() {
  return useQuery({
    queryKey: ['shop', 'info'],
    queryFn: shopApi.getInfo,
    staleTime: 10 * 60 * 1000,
  })
}
