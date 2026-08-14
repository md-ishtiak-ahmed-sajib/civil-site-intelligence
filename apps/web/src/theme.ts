import { createDarkTheme, createLightTheme, type BrandVariants } from '@fluentui/react-components'
const civilBrand: BrandVariants = {
  10: '#020403', 20: '#0c1f18', 30: '#123127', 40: '#164536', 50: '#1b5945', 60: '#1f6e55',
  70: '#268468', 80: '#389b7c', 90: '#59b093', 100: '#75c5a8', 110: '#91d8bc', 120: '#afe8d0',
  130: '#cdf4e2', 140: '#e2faee', 150: '#f0fff7', 160: '#f8fffb',
}
export const lightTheme = createLightTheme(civilBrand)
export const darkTheme = createDarkTheme(civilBrand)

