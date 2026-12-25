import '@fontsource/lato/300.css';
import '@fontsource/lato/400.css';
import '@fontsource/lato/700.css';
import './index.css';
import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import App from './App'

try {
  // Remove the dataset files and runs saved by earlier frontend versions.
  window.indexedDB?.deleteDatabase('dataforge-dataset-history')
} catch {
  // The app can run when the browser disables IndexedDB.
}

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <App />
  </StrictMode>,
)
