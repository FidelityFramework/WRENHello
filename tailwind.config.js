/** @type {import('tailwindcss').Config} */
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
    themes: ["dark", "light", "cupcake"],
  },
}
