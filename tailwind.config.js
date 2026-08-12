/** @type {import('tailwindcss').Config} */
// Themes lifted directly from braidpoint-site (hugo/tailwind.config.js):
// brand teal/blue/orange over neutral surfaces, one light + one dark.
export default {
  content: [
    "./src/Frontend/**/*.{fs,js,jsx,ts,tsx}",
    "./index.html"
  ],
  theme: {
    extend: {},
  },
  plugins: [require("daisyui")],
  daisyui: {
    themes: [
      {
        light: {
          "primary": "#a85b18",           // Brand rust (dominant on the site)
          "primary-content": "#ffffff",
          "secondary": "#f58220",         // Brand orange
          "secondary-content": "#ffffff",
          "accent": "#009d91",            // Teal — highlight only
          "accent-content": "#ffffff",
          "neutral": "#323232",           // Brand dark gray
          "neutral-content": "#eaeaea",
          // Subdued off-white ramp (not full white — softer on the eyes,
          // closer to the remembered braidpoint light treatment)
          "base-100": "#ebedf0",
          "base-200": "#e0e2e7",
          "base-300": "#d3d6dd",
          "base-content": "#323232",
          "info": "#009bab",              // Brand teal variant
          "info-content": "#ffffff",
          "success": "#22c55e",
          "success-content": "#ffffff",
          "warning": "#f58220",           // Brand orange
          "warning-content": "#ffffff",
          "error": "#be350e",             // Logo red-rust
          "error-content": "#ffffff",
        },
        dark: {
          "primary": "#f58220",           // Brand orange pops on dark
          "primary-content": "#1a1a1a",
          "secondary": "#a85b18",         // Brand rust
          "secondary-content": "#eaeaea",
          "accent": "#00b4a6",            // Teal — highlight only
          "accent-content": "#1a1a1a",
          "neutral": "#2a2a2a",           // Neutral dark gray
          "neutral-content": "#eaeaea",
          "base-100": "#1a1a1a",          // Neutral dark background
          "base-200": "#242424",          // Slightly lighter
          "base-300": "#2e2e2e",          // Card backgrounds
          "base-content": "#eaeaea",      // Brand light gray text
          "info": "#00b4a6",              // Lighter teal
          "info-content": "#1a1a1a",
          "success": "#4ade80",
          "success-content": "#1a1a1a",
          "warning": "#f58220",           // Brand orange
          "warning-content": "#1a1a1a",
          "error": "#e2593a",             // Lifted red-rust for dark
          "error-content": "#1a1a1a",
        },
      },
    ],
    // data-theme on <html> is the single authority (same rationale as the
    // braidpoint-site config): no prefers-color-scheme auto-theming.
    darkTheme: false,
  },
}
