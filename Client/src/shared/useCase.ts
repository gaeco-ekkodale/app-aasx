// Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
//
// This file is part of the gaeco platform system.
//
// Use of this file is governed by the terms of the license
// in LICENSE.md at the root of this repository.
// Unauthorized copying, modification, distribution, or use of this file,
// via any medium, is strictly prohibited except as expressly permitted
// under that license.

import { createContext, useCallback, useContext, useEffect, useState } from 'react'
import { useQuery } from '@tanstack/react-query'
import { getSetup } from '../api/aasx'

const LAST_USE_CASE_KEY = 'aasx.useCase'

function readLastUseCase(): string | null {
  try {
    return window.localStorage.getItem(LAST_USE_CASE_KEY)
  } catch {
    return null
  }
}

function rememberUseCase(id: string | null) {
  try {
    if (id) window.localStorage.setItem(LAST_USE_CASE_KEY, id)
    else window.localStorage.removeItem(LAST_USE_CASE_KEY)
  } catch {
    // storage blocked - nothing to remember
  }
}

/**
 * The setup (GET /api/setup) in the use case the user chose among those assigned to the app,
 * remembered in the browser; `fixed` (the use case of the host's selection) wins over the choice.
 * No use case: the service takes the only assigned one. A choice the service reports as not
 * assigned is dropped.
 */
export function useSetup({ initial, fixed }: { initial?: string | null; fixed?: string | null } = {}) {
  const [chosen, setChosen] = useState<string | null>(() => initial ?? readLastUseCase())
  const choose = useCallback((id: string | null) => {
    rememberUseCase(id)
    setChosen(id)
  }, [])

  const requested = fixed ?? chosen
  const setup = useQuery({ queryKey: ['setup', requested], queryFn: () => getSetup(requested) })

  const dropChoice = !fixed && setup.data?.useCase.state === 'not-assigned'
  if (dropChoice && chosen !== null) setChosen(null)
  useEffect(() => {
    if (dropChoice) rememberUseCase(null)
  }, [dropChoice])

  return { setup, choose }
}

/** The use case the components below work in: one of those assigned to the app. */
export const UseCaseContext = createContext<string>('')

export const useUseCase = () => useContext(UseCaseContext)
