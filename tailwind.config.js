/** @type {import('tailwindcss').Config} */
export default {
  content: [
    "./index.html",
    "./src/**/*.{js,ts,jsx,tsx}",
  ],
  theme: {
    extend: {
      fontFamily: {
        sans: ['"Segoe UI Variable Text"', '"Segoe UI"', 'Inter', 'ui-sans-serif', 'system-ui', 'sans-serif'],
      },
      colors: {
        acrylic: {
          bg: "rgba(16, 16, 20, 0.8)",
          border: "rgba(255, 255, 255, 0.08)",
        },
      },
      backdropBlur: {
        acrylic: "20px",
      },
    },
  },
  plugins: [],
};