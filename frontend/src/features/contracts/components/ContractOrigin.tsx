import { Link } from 'react-router-dom';
import { ROUTES } from '@/constants/routes';

/** Router state set when a related record is opened from a contract page. */
export type ContractOriginState = { fromContract?: string };

export const contractOrigin = (state: unknown) => (state as ContractOriginState | null)?.fromContract;

export function ContractCrumbs({ code, separator = <span className="breadcrumb__separator">/</span> }: { code: string; separator?: JSX.Element }) {
  return <>
    <Link to={ROUTES.contracts}>Hợp đồng</Link>{separator}
    <Link to={ROUTES.contractDetail(code)}>{code}</Link>{separator}
  </>;
}
