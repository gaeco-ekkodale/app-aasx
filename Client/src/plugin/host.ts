// Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
//
// This file is part of the gaeco platform system.
//
// Use of this file is governed by the terms of the license
// in LICENSE.md at the root of this repository.
// Unauthorized copying, modification, distribution, or use of this file,
// via any medium, is strictly prohibited except as expressly permitted
// under that license.

import { createContext, useContext } from 'react'
import type { PluginProps } from './props'

/** The host's props, for the components below the exposed module. */
export const HostContext = createContext<PluginProps>({})

export const useHost = () => useContext(HostContext)
