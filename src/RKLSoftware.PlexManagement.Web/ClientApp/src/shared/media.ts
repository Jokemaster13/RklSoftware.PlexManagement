export type MediaStreamDto = {
  streamId?: string | null;
  streamType: number;
  streamTypeName?: string | null;
  codec?: string | null;
  profile?: string | null;
  language?: string | null;
  displayTitle?: string | null;
  width?: number | null;
  height?: number | null;
  channels?: number | null;
  bitrate?: number | null;
  selected: boolean;
};

export type MediaPartDto = {
  partId: string;
  filePath?: string | null;
  sizeBytes?: number | null;
  sizeDisplay?: string | null;
  container?: string | null;
  streams: MediaStreamDto[];
};

export type MediaVersionDto = {
  mediaId: string;
  container?: string | null;
  videoCodec?: string | null;
  videoProfile?: string | null;
  videoFrameRate?: string | null;
  audioCodec?: string | null;
  resolution?: string | null;
  width?: number | null;
  height?: number | null;
  audioChannels?: number | null;
  bitrate?: number | null;
  duration?: string | null;
  parts: MediaPartDto[];
};

export type MediaDetailDto = {
  ratingKey: string;
  type: string;
  title: string;
  year?: number | null;
  confirmationDisplay: string;
  libraryTitle?: string | null;
  librarySectionId?: number | null;
  guid?: string | null;
  duration?: string | null;
  durationLabel?: string | null;
  summary?: string | null;
  contentRating?: string | null;
  studio?: string | null;
  directors?: string[];
  genres?: string[];
  cast?: string[];
  videoSummary?: string | null;
  audioSummary?: string | null;
  subtitleSummary?: string | null;
  showTitle?: string | null;
  seasonTitle?: string | null;
  seasonIndex?: number | null;
  episodeIndex?: number | null;
  childCount?: number | null;
  episodeCount?: number | null;
  parentRatingKey?: string | null;
  grandparentRatingKey?: string | null;
  canDelete: boolean;
  allowMediaDeletion: boolean;
  versions: MediaVersionDto[];
};
