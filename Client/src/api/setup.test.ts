// Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
//
// This file is part of the gaeco platform system.
//
// Use of this file is governed by the terms of the license
// in LICENSE.md at the root of this repository.
// Unauthorized copying, modification, distribution, or use of this file,
// via any medium, is strictly prohibited except as expressly permitted
// under that license.

import { describe, expect, it } from 'vitest'
import { isSetUp } from './aasx'
import type { SetupStatus } from '../types'

const setup = (oks: boolean[]): SetupStatus => ({
  useCase: { id: null, name: null, state: 'missing' },
  useCases: [],
  caughtUp: true,
  requirements: oks.map((ok, i) => ({ key: String(i), title: '', detail: '', ok })),
  user: { canCheckIn: false, missing: [] },
})

describe('isSetUp', () => {
  it('needs every requirement', () => {
    expect(isSetUp(setup([true, true]))).toBe(true)
    expect(isSetUp(setup([true, false]))).toBe(false)
  })

  it('is false without an answer', () => {
    expect(isSetUp(undefined)).toBe(false)
  })
})
