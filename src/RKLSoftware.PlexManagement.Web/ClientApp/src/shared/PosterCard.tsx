import { useState } from 'react';

export function PosterCard({
  href,
  thumbUrl,
  title,
  subtitle
}: {
  href: string;
  thumbUrl?: string | null;
  title: string;
  subtitle?: string | null;
}) {
  const [failed, setFailed] = useState(false);
  return (
    <a className="poster-card" href={href}>
      {thumbUrl && !failed ? (
        <img className="poster-card__image" src={thumbUrl} alt="" onError={() => setFailed(true)} />
      ) : (
        <div className="poster-card__image poster-card__placeholder" aria-hidden="true">{title}</div>
      )}
      <div className="poster-card__title">{title}</div>
      {subtitle ? <div className="poster-card__meta">{subtitle}</div> : null}
    </a>
  );
}
