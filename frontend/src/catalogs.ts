import type { Column } from './CatalogPage'

export const serviceColumns: readonly Column[] = [
  { key: 'code', label: 'Code', type: 'text' },
  { key: 'name', label: 'Name', type: 'text' },
  { key: 'durationMinutes', label: 'Duration (minutes)', type: 'number', step: '1' },
  { key: 'price', label: 'Price', type: 'number', step: '0.01' },
  { key: 'isVaccination', label: 'Vaccination', type: 'checkbox' },
]

export const medicationColumns: readonly Column[] = [
  { key: 'sku', label: 'SKU', type: 'text' },
  { key: 'name', label: 'Name', type: 'text' },
  { key: 'dosageForm', label: 'Dosage form', type: 'text' },
  { key: 'purchasePrice', label: 'Purchase price', type: 'number', step: '0.01' },
  { key: 'salePrice', label: 'Sale price', type: 'number', step: '0.01' },
]
