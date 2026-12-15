// Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
//
// This file is part of the gaeco platform system.
//
// Use of this file is governed by the terms of the license
// in LICENSE.md at the root of this repository.
// Unauthorized copying, modification, distribution, or use of this file,
// via any medium, is strictly prohibited except as expressly permitted
// under that license.

import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import StandaloneApp from './StandaloneApp'
import './index.css'

async function start() {
  // Standalone dev only: answer the API from the in-browser fake (npm run dev:mock).
  if (import.meta.env.VITE_USE_MOCK === 'true') {
    const { installMockApi } = await import('./mocks/mockApi')
    installMockApi()
  }
  createRoot(document.getElementById('root')!).render(
    <StrictMode>
      <StandaloneApp />
    </StrictMode>,
  )
}

void start()
