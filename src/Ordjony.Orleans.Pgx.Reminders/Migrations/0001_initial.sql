CREATE TABLE orln.reminders (
    grain_id       text        NOT NULL,
    reminder_name  text        NOT NULL,
    grain_hash     bigint      NOT NULL,
    start_at       timestamptz NOT NULL,
    period         interval    NOT NULL,
    etag           text        NOT NULL,
    PRIMARY KEY (grain_id, reminder_name)
);

CREATE INDEX reminders_grain_hash_idx ON orln.reminders (grain_hash);
