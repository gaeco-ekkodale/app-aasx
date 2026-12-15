// Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
//
// This file is part of the gaeco platform system.
//
// Use of this file is governed by the terms of the license
// in LICENSE.md at the root of this repository.
// Unauthorized copying, modification, distribution, or use of this file,
// via any medium, is strictly prohibited except as expressly permitted
// under that license.

import { useQuery } from '@tanstack/react-query'
import { getAas, getElementAas, isSetUp } from './api/aasx'
import { AasPanel } from './components/AasPanel'
import { SetupPanel } from './components/SetupPanel'
import { useHost } from './plugin/host'
import type { ViewerProps } from './plugin/props'
import { PluginShell } from './shared/PluginShell'
import { ErrorBox, Hint, Spinner } from './shared/ui'
import { UseCaseContext, useSetup } from './shared/useCase'
import { DocumentViewerProvider } from './viewer/DocumentViewer'
import './index.css'

const AAS_RESOURCE = 'https://gaeco.ekkodale.com/ontology/mont#AASResource'

/**
 * Viewer "AAS" in the PluginHost's viewer bar (container label app.mfe.viewer.*): the Asset
 * Administration Shells of the selected node, read-only - digital nameplate and handover documents,
 * read live from BaSyx. Documents open below in the host's FileViewer. It reads in the use case of the
 * selection when the host names one, otherwise in the use case chosen in the app.
 */
export default function AasViewer(props: ViewerProps) {
  return (
    <PluginShell host={props}>
      <DocumentViewerProvider layout="stacked">
        {(pane) => (
          <div className="flex min-h-0 flex-1 flex-col overflow-y-auto">
            <AasOfSelection />
            {pane}
          </div>
        )}
      </DocumentViewerProvider>
    </PluginShell>
  )
}

function AasOfSelection() {
  const { selection } = useHost()
  const nodeId = selection?.nodeId ?? null
  const isAas = selection?.classification === AAS_RESOURCE

  const { setup, choose } = useSetup({ fixed: selection?.useCaseId })
  const useCase = setup.data?.useCase.state === 'ok' ? setup.data.useCase.id : null
  const ready = !!useCase && isSetUp(setup.data)
  const aas = useQuery({
    queryKey: ['viewer', nodeId, isAas, useCase],
    queryFn: () => (isAas ? getAas(useCase!, nodeId!) : getElementAas(useCase!, nodeId!)),
    enabled: !!nodeId && ready,
  })

  if (setup.isLoading) return <Spinner />
  if (setup.error) return <ErrorBox error={setup.error} prefix="Der AASX-Dienst ist nicht erreichbar" />
  if (selection?.useCaseId && setup.data?.useCase.state === 'not-assigned')
    return <Hint>Der Use Case dieses Knotens ist AASX nicht zugewiesen.</Hint>
  if (setup.data && !ready) return <SetupPanel setup={setup.data} compact onUseCase={selection?.useCaseId ? undefined : choose} />
  if (!nodeId) return <Hint>Einen Knoten auswählen, um seine Verwaltungsschalen (AAS) zu sehen.</Hint>
  if (aas.isLoading) return <Spinner label="AAS wird geladen…" />
  if (aas.error) return <ErrorBox error={aas.error} prefix="AAS konnte nicht geladen werden" />

  const links = aas.data ?? []
  if (!links.length) return <Hint>Mit diesem Knoten ist keine Verwaltungsschale (AAS) verknüpft.</Hint>

  return (
    <UseCaseContext.Provider value={useCase!}>
      <div className="space-y-4 p-3">
        {links.map((link, i) => (
          <AasPanel key={link.nodeId || link.aasId} aas={link} defaultOpen={i === 0} />
        ))}
      </div>
    </UseCaseContext.Provider>
  )
}
