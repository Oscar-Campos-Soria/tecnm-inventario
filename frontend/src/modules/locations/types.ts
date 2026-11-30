export interface LocationItem {
  locationId: number
  code: string
  name: string
  locationTypeCode: string
  parentLocationId: number | null
  version: number
  // Activos vigentes directamente aquí y cuántos con falla o en mantenimiento; null sin assets.view.
  assetCount?: number | null
  attentionCount?: number | null
}

export interface LocationDetail {
  locationId: number
  code: string
  name: string
  locationTypeCode: string
  parentLocationId: number | null
  breadcrumb: string[]
  version: number
}

export interface PagedResult<T> {
  items: T[]
  pageNumber: number
  pageSize: number
  totalCount: number
  totalPages: number
}

export interface LocationAssetItem {
  assetId: number
  inventoryCode: string
  assetTypeName: string
  statusName: string
  locationName: string | null
}

export interface LocationTypeItem {
  id: number
  code: string
  name: string
}

export interface CreateLocationInput {
  code: string
  name: string
  locationTypeId: number
  parentLocationId?: number | null
}

export interface UpdateLocationInput {
  name: string
  locationTypeId: number
  parentLocationId?: number | null
}

export interface CreateLocationResponse {
  locationId: number
  code: string
  version: number
}

export interface UpdateLocationResponse {
  locationId: number
  version: number
}

export interface DeleteLocationResponse {
  locationId: number
  deleted: boolean
}
