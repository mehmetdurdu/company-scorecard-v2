import { useCallback, useEffect, useState } from 'react';
import { ApiError } from '../auth/apiClient';
import {
  jobApi,
  type JobDetail,
  type PlanLineInput,
  type RevenuePlanPreview,
  type SavePlanInput,
} from './api';
import { useJobWrite } from './useJob';

/** How long the editor waits after the last keystroke before it asks the server (spec 0004, S-3). */
export const previewDelayMs = 300;

type Judged = { key: string; preview: RevenuePlanPreview | null; error: ApiError | null };

/**
 * The server's judgement of the editor's lines, asked again a moment after every change (AD-6: the total and
 * its difference come from the API). Only an answer for the lines on screen counts: `checking` is true until it
 * arrives, so a save never rides on an old total. `prime` takes an answer already in hand (the template
 * preview) for the lines it made.
 */
export function useLinesPreview(jobId: string, lines: PlanLineInput[]) {
  const key = JSON.stringify(lines);
  const [judged, setJudged] = useState<Judged | null>(null);

  useEffect(() => {
    if (lines.length === 0 || judged?.key === key) return;
    let live = true;
    const timer = setTimeout(() => {
      jobApi.previewLines(jobId, lines).then(
        (preview) => live && setJudged({ key, preview, error: null }),
        (error: unknown) =>
          live && setJudged({ key, preview: null, error: error instanceof ApiError ? error : null }),
      );
    }, previewDelayMs);
    return () => {
      live = false;
      clearTimeout(timer);
    };
    // `lines` is read through `key`: a new array with the same lines asks nothing.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [jobId, key]);

  const prime = useCallback(
    (primed: PlanLineInput[], preview: RevenuePlanPreview) =>
      setJudged({ key: JSON.stringify(primed), preview, error: null }),
    [],
  );

  const current = judged?.key === key ? judged : null;
  return {
    preview: current?.preview ?? null,
    error: current?.error ?? null,
    checking: lines.length > 0 && current === null,
    prime,
  };
}

/** Saves the plan on the version the editor was opened with; the panel then shows the server's answer. */
export function useSavePlan(job: JobDetail) {
  return useJobWrite((input: SavePlanInput) => jobApi.savePlan(job, input));
}
