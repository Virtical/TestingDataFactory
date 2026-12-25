import type { EnumRequest } from '../lib/builderModel';
import { request } from './request';

export type EnumSuggestion = { value: string; sourceUrl: string | null };

export function suggestEnum(body: EnumRequest, signal: AbortSignal) {
    return request<EnumSuggestion[]>('/api/enum/suggest', { method: 'POST', body, signal });
}
