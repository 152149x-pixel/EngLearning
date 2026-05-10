import api from '../api/client'
import type { GenerationJobAccepted, GenerationJobDetail } from '../types/api'

const ACTIVE_STATUSES = new Set(['queued', 'running'])

export const waitForGenerationJob = async <T>(
  accepted: GenerationJobAccepted,
  options: { intervalMs?: number; timeoutMs?: number } = {},
): Promise<T> => {
  const intervalMs = options.intervalMs ?? 2000
  const timeoutMs = options.timeoutMs ?? 10 * 60 * 1000
  const deadline = Date.now() + timeoutMs

  while (Date.now() < deadline) {
    const detail = await api.get<GenerationJobDetail>(`/api/generation-jobs/${accepted.jobId}?includePayload=false`)

    if (detail.status === 'succeeded') {
      const completedDetail = await api.get<GenerationJobDetail>(`/api/generation-jobs/${accepted.jobId}`)
      return completedDetail.resultPayload as T
    }

    if (!ACTIVE_STATUSES.has(detail.status)) {
      throw new Error(detail.errorMessage || 'Generation job failed.')
    }

    await new Promise((resolve) => window.setTimeout(resolve, intervalMs))
  }

  throw new Error('Generation job timed out.')
}
