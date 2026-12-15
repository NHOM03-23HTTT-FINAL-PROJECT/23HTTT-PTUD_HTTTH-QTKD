/**
 * Helpers for read-only accounting access on the volume version history screen (SYS-OUT-14).
 */
export function isAccountingOutputViewer(roles?: readonly string[] | null): boolean {
  return Boolean(roles?.includes('NV_KTOAN') || roles?.includes('TP_KTOAN'));
}

/**
 * Resolves the selected locked version ID for versionDetail().
 * Accounting roles (NV_KTOAN, TP_KTOAN) can only inspect locked snapshots and must never
 * request live working data even when opening a direct `?version=working` URL.
 */
export function resolveHistoryVersionId(
  paramVersion: string | null | undefined,
  latestVersionId: string | null | undefined,
  isAccounting: boolean,
): string {
  const effective = paramVersion ?? latestVersionId ?? '';
  if (effective === 'working') {
    return isAccounting ? (latestVersionId ?? '') : '';
  }
  return effective;
}

/**
 * Resolves the active radio selection key shown in the version selector table.
 */
export function resolveSelectedHistoryVersion(
  paramVersion: string | null | undefined,
  latestVersionId: string | null | undefined,
  isAccounting: boolean,
): string {
  const effective = paramVersion ?? latestVersionId ?? '';
  if (effective === 'working' && isAccounting) {
    return latestVersionId ?? '';
  }
  return effective;
}

/**
 * Accounting roles must not open a live working line while the period is Adjusting.
 */
export function canOpenLiveOutputLine(line: string, periodStatus: string, isAccounting: boolean): boolean {
  return Boolean(line) && !(isAccounting && periodStatus === 'Adjusting');
}
