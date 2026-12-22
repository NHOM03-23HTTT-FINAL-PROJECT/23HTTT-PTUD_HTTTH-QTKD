import { lazy, useState, type ComponentType } from 'react';

const loaders: (() => Promise<unknown>)[] = [];

/** Code của màn hình chỉ tải khi mở lần đầu; gói JavaScript ban đầu nhỏ hơn nhiều. */
export function lazyPage<M, K extends keyof M>(load: () => Promise<M>, name: K): M[K] {
  let loaded: ComponentType<object> | undefined;
  const fetchPage = () => load().then(module => {
    loaded = module[name] as ComponentType<object>;
    return { default: loaded };
  });
  const Lazy = lazy(fetchPage);
  loaders.push(fetchPage);
  function Page(props: object) {
    // Chọn một lần cho mỗi lần mount để không mount lại (mất state) khi code vừa tải xong.
    const [Component] = useState<ComponentType<object>>(() => loaded ?? Lazy);
    return <Component {...props} />;
  }
  return Page as M[K];
}

/** Tải sẵn mọi màn hình, dùng khi render không chờ được (kiểm thử phía server). */
export const preloadPages = () => Promise.all(loaders.map(load => load()));
