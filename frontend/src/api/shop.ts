import { api } from './client'
import type { ShopInfo } from '../types/shop'

export const shopApi = {
  getInfo: () => api.get<ShopInfo>('/shop'),
}
