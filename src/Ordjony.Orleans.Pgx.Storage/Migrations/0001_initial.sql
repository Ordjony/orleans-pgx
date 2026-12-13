CREATE TABLE orln.grain_state (
    grain_id     text        NOT NULL,
    state_name   text        NOT NULL,
    grain_type   text        NOT NULL,
    payload      jsonb       NOT NULL,
    etag         text        NOT NULL,
    modified_on  timestamptz NOT NULL,
    PRIMARY KEY (grain_id, state_name)
);

CREATE INDEX grain_state_grain_type_idx ON orln.grain_state (grain_type);
