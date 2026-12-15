// Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
//
// This file is part of the gaeco platform system.
//
// Use of this file is governed by the terms of the license
// in LICENSE.md at the root of this repository.
// Unauthorized copying, modification, distribution, or use of this file,
// via any medium, is strictly prohibited except as expressly permitted
// under that license.

import type { SetupStatus } from '../types'
import { Section } from '../shared/ui'
import { UseCasePicker } from './UseCasePicker'

/**
 * What the admin still has to set up (GET /api/setup). The app creates neither use cases nor
 * rights: it shows what is missing, so the admin can assign the use cases in PlatformConfig and grant
 * the rights in the Access module. With several use cases assigned, the user chooses one here.
 */
export function SetupPanel({
  setup,
  compact = false,
  onUseCase,
}: {
  setup: SetupStatus
  compact?: boolean
  onUseCase?: (id: string | null) => void
}) {
  const open = setup.requirements.filter((r) => !r.ok)
  return (
    <div className={compact ? 'space-y-2 p-3' : 'mx-auto max-w-3xl space-y-4 p-6'}>
      {onUseCase && <UseCasePicker useCases={setup.useCases} selectedId={setup.useCase.id} onSelect={onUseCase} />}
      <Section title="Einrichtung">
        <p className="mb-3 text-sm text-gray-600">
          {open.length
            ? 'AASX ist noch nicht eingerichtet. Folgende Freigaben vergibt ein Administrator:'
            : 'AASX ist eingerichtet.'}
        </p>
        <ul className="space-y-2" aria-label="Voraussetzungen">
          {setup.requirements.map((r) => (
            <li key={r.key} className="flex items-start gap-2 text-sm">
              <StateIcon ok={r.ok} />
              <span className="min-w-0">
                <span className="font-semibold text-gray-900">{r.title}</span>
                {r.detail && <span className="block text-gray-600">{r.detail}</span>}
              </span>
            </li>
          ))}
        </ul>
        {!setup.caughtUp && (
          <p className="mt-3 text-xs text-gray-500">Der Dienst liest die Plattformdaten noch ein; die Liste kann sich noch ändern.</p>
        )}
      </Section>
      {!compact && <UserGrants setup={setup} />}
    </div>
  )
}

/** What the signed-in user lacks for uploading and removing an AAS; nothing when complete. */
export function UserGrants({ setup }: { setup: SetupStatus }) {
  if (setup.user.canCheckIn || !setup.user.missing.length) return null
  return (
    <div className="rounded-md border border-amber-200 bg-amber-50 p-3 text-sm text-amber-900" role="status">
      <div className="font-semibold">Sie können AAS ansehen, aber nicht hochladen oder entfernen. Es fehlt:</div>
      <ul className="mt-1 list-disc pl-5">
        {setup.user.missing.map((m) => (
          <li key={m}>{m}</li>
        ))}
      </ul>
    </div>
  )
}

function StateIcon({ ok }: { ok: boolean }) {
  return (
    <span
      aria-label={ok ? 'erfüllt' : 'fehlt'}
      className={`mt-0.5 inline-flex h-4 w-4 shrink-0 items-center justify-center rounded-full text-[10px] font-bold text-white ${
        ok ? 'bg-emerald-600' : 'bg-amber-500'
      }`}
    >
      {ok ? '✓' : '!'}
    </span>
  )
}
