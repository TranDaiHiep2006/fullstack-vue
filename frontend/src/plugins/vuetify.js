import { createVuetify } from 'vuetify'
import * as components from 'vuetify/components'
import * as directives from 'vuetify/directives'
import '@mdi/font/css/materialdesignicons.css'
import 'vuetify/styles'

export default createVuetify({
  components,
  directives,
  theme: {
    defaultTheme: 'light',
    themes: {
      light: {
        colors: {
          primary: '#14532d',
          secondary: '#64748b',
          background: '#f5f6f7',
          surface: '#ffffff',
        },
      },
    },
  },
  defaults: { global: { density: 'comfortable' } },
})
