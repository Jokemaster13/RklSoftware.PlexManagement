import { Fragment, useEffect, useRef } from 'react';
import type { MediaDetailDto, MediaPartDto, MediaStreamDto, MediaVersionDto } from './media';

function dash(value?: string | null): string {
  return value && value.trim().length > 0 ? value : '—';
}

function prettyCodec(codec?: string | null): string | null {
  if (!codec?.trim()) {
    return null;
  }

  switch (codec.trim().toLowerCase()) {
    case 'h264':
    case 'avc':
      return 'H.264';
    case 'hevc':
    case 'h265':
      return 'HEVC';
    case 'mpeg4':
      return 'MPEG-4';
    case 'mpeg2video':
      return 'MPEG-2';
    case 'vp9':
      return 'VP9';
    case 'av1':
      return 'AV1';
    case 'eac3':
      return 'E-AC-3';
    case 'ac3':
      return 'AC3';
    case 'dca':
    case 'dts':
      return 'DTS';
    case 'truehd':
      return 'TrueHD';
    case 'aac':
      return 'AAC';
    case 'flac':
      return 'FLAC';
    case 'opus':
      return 'Opus';
    case 'mp3':
      return 'MP3';
    case 'pcm':
      return 'PCM';
    case 'srt':
    case 'subrip':
      return 'SRT';
    case 'ass':
    case 'ssa':
      return 'ASS';
    case 'pgs':
    case 'hdmv_pgs_subtitle':
      return 'PGS';
    case 'vobsub':
    case 'dvd_subtitle':
      return 'VobSub';
    default:
      return codec.trim().toUpperCase();
  }
}

function formatBitrate(bitrate?: number | null): string | null {
  if (bitrate == null || bitrate <= 0) {
    return null;
  }

  if (bitrate >= 1000) {
    const mbps = bitrate / 1000;
    return `${mbps >= 10 ? mbps.toFixed(0) : mbps.toFixed(1)} Mbps`;
  }

  return `${bitrate} kbps`;
}

function formatChannels(channels?: number | null): string | null {
  if (channels == null || channels <= 0) {
    return null;
  }

  if (channels === 1) {
    return 'Mono';
  }

  if (channels === 2) {
    return 'Stereo';
  }

  if (channels === 6) {
    return '5.1';
  }

  if (channels === 8) {
    return '7.1';
  }

  return `${channels} ch`;
}

function join(parts: Array<string | null | undefined>): string | null {
  const values = parts.map((part) => part?.trim()).filter((part): part is string => !!part && part.length > 0);
  return values.length > 0 ? values.join(' / ') : null;
}

function TechRows({ rows }: { rows: Array<[string, string | null | undefined]> }) {
  const visible = rows.filter(([, value]) => value && value.trim().length > 0);
  if (visible.length === 0) {
    return null;
  }

  return (
    <dl className="plex-tech">
      {visible.map(([label, value], index) => (
        <Fragment key={`${label}-${index}`}>
          <dt>{label}</dt>
          <dd>{value}</dd>
        </Fragment>
      ))}
    </dl>
  );
}

function StreamBlock({
  heading,
  streams,
  extra,
  streamDetails = true
}: {
  heading: string;
  streams: MediaStreamDto[];
  extra?: Array<[string, string | null | undefined]>;
  streamDetails?: boolean;
}) {
  if (streams.length === 0 && !(extra && extra.some(([, value]) => value && value.trim()))) {
    return (
      <div className="plex-file-stream-group">
        <h4 className="plex-file-heading">{heading}</h4>
        <p className="text-body-secondary mb-0">None</p>
      </div>
    );
  }

  return (
    <div className="plex-file-stream-group">
      <h4 className="plex-file-heading">{heading}</h4>
      {extra ? <TechRows rows={extra} /> : null}
      {streams.map((stream, index) => (
        <div key={stream.streamId || `${heading}-${index}`} className="plex-file-stream">
          {stream.displayTitle || streams.length > 1 ? (
            <p className="plex-file-stream-title">
              {dash(stream.displayTitle || `${heading} ${index + 1}`)}
              {stream.selected ? <span className="badge text-bg-secondary ms-2">Selected</span> : null}
            </p>
          ) : null}
          {streamDetails ? (
            <TechRows
              rows={[
                ['Codec', join([prettyCodec(stream.codec), stream.profile])],
                ['Language', stream.language],
                ['Channels', formatChannels(stream.channels)],
                ['Resolution', stream.width && stream.height ? `${stream.width}×${stream.height}` : null],
                ['Bitrate', formatBitrate(stream.bitrate)]
              ]}
            />
          ) : null}
        </div>
      ))}
    </div>
  );
}

function PartBlock({
  part,
  index,
  version
}: {
  part: MediaPartDto;
  index: number;
  version: MediaVersionDto;
}) {
  const streams = part.streams ?? [];
  const video = streams.filter((stream) => stream.streamType === 1);
  const audio = streams.filter((stream) => stream.streamType === 2);
  const subtitles = streams.filter((stream) => stream.streamType === 3);
  const audioChannels = audio.find((stream) => stream.channels != null)?.channels ?? version.audioChannels;

  return (
    <div className="plex-file-part">
      {part.filePath ? <p className="mono plex-file-path">{part.filePath}</p> : (
        <p className="text-body-secondary mb-1">Part {part.partId || index + 1}</p>
      )}
      <TechRows
        rows={[
          ['Size', part.sizeDisplay],
          ['Container', part.container || version.container],
          ['Duration', version.duration]
        ]}
      />
      <StreamBlock
        heading="Video"
        streams={video}
        streamDetails={false}
        extra={[
          ['Codec', join([prettyCodec(version.videoCodec), version.videoProfile])],
          ['Resolution', version.resolution],
          ['Frame rate', version.videoFrameRate],
          ['Bitrate', formatBitrate(version.bitrate)]
        ]}
      />
      <StreamBlock
        heading="Audio"
        streams={audio.map((stream, streamIndex) => (
          streamIndex === 0 && stream.channels == null && audioChannels != null
            ? { ...stream, channels: audioChannels }
            : stream
        ))}
        extra={audio.length === 0 ? [
          ['Codec', prettyCodec(version.audioCodec)],
          ['Channels', formatChannels(version.audioChannels)]
        ] : undefined}
      />
      <StreamBlock heading="Subtitles" streams={subtitles} />
    </div>
  );
}

function VersionBlock({ version, index, total }: { version: MediaVersionDto; index: number; total: number }) {
  const parts = version.parts ?? [];
  return (
    <section className="plex-file-version">
      {total > 1 ? <h3 className="h6">Version {version.mediaId || index + 1}</h3> : null}
      {parts.length === 0 ? (
        <p className="text-body-secondary mb-0">No files on this version.</p>
      ) : parts.map((part, partIndex) => (
        <PartBlock key={part.partId || String(partIndex)} part={part} index={partIndex} version={version} />
      ))}
    </section>
  );
}

export function FileInfoModal({
  item,
  onClose
}: {
  item: MediaDetailDto;
  onClose: () => void;
}) {
  const closeRef = useRef<HTMLButtonElement>(null);

  useEffect(() => {
    closeRef.current?.focus();
    document.body.classList.add('modal-open');
    function onKey(event: KeyboardEvent): void {
      if (event.key === 'Escape') {
        onClose();
      }
    }
    document.addEventListener('keydown', onKey);
    return () => {
      document.body.classList.remove('modal-open');
      document.removeEventListener('keydown', onKey);
    };
  }, [onClose]);

  const leaf = item.type === 'movie' || item.type === 'episode';
  const versions = item.versions ?? [];

  return (
    <>
      <div className="modal-backdrop fade show" onClick={onClose}></div>
      <div className="modal fade show d-block" tabIndex={-1} role="presentation" onClick={onClose}>
        <div className="modal-dialog modal-dialog-centered modal-lg modal-dialog-scrollable" onClick={(event) => event.stopPropagation()}>
          <div
            className="modal-content plex-file-modal"
            role="dialog"
            aria-modal="true"
            aria-labelledby="file-info-title"
          >
            <div className="modal-header">
              <h2 className="modal-title h5" id="file-info-title">File info</h2>
              <button ref={closeRef} type="button" className="btn-close" aria-label="Close" onClick={onClose}></button>
            </div>
            <div className="modal-body">
              <h3 className="plex-file-modal__title">{item.confirmationDisplay || item.title}</h3>
              {leaf ? (
                <dl className="plex-tech plex-file-modal__tech">
                  <dt>Video</dt>
                  <dd>{dash(item.videoSummary)}</dd>
                  <dt>Audio</dt>
                  <dd>{dash(item.audioSummary)}</dd>
                  <dt>Subtitles</dt>
                  <dd>{dash(item.subtitleSummary)}</dd>
                </dl>
              ) : (
                <p className="text-body-secondary">
                  {item.type === 'show'
                    ? `${item.childCount != null ? `${item.childCount} seasons. ` : ''}${item.episodeCount != null ? `${item.episodeCount} episodes. ` : ''}File details live on each episode.`
                    : item.type === 'season'
                      ? `${item.episodeCount != null ? `${item.episodeCount} episodes. ` : ''}File details live on each episode.`
                      : 'This item has no media files in this view.'}
                </p>
              )}
              {versions.length > 0 ? (
                <>
                  <p className="text-body-secondary small">Paths are on the Plex server, not this web server.</p>
                  {versions.map((version, versionIndex) => (
                    <VersionBlock
                      key={version.mediaId || String(versionIndex)}
                      version={version}
                      index={versionIndex}
                      total={versions.length}
                    />
                  ))}
                </>
              ) : leaf ? (
                <p className="text-body-secondary mb-0">No media files on this item.</p>
              ) : null}
            </div>
            <div className="modal-footer">
              <button type="button" className="btn btn-secondary" onClick={onClose}>Close</button>
            </div>
          </div>
        </div>
      </div>
    </>
  );
}
