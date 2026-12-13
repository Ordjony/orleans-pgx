CREATE TABLE orln.membership_version (
    cluster_id  text PRIMARY KEY,
    version     int  NOT NULL
);

CREATE TABLE orln.membership (
    cluster_id       text        NOT NULL,
    address          text        NOT NULL,
    port             int         NOT NULL,
    generation       int         NOT NULL,
    silo_name        text        NOT NULL,
    host_name        text        NOT NULL,
    role_name        text        NULL,
    status           int         NOT NULL,
    proxy_port       int         NOT NULL,
    update_zone      int         NOT NULL,
    fault_zone       int         NOT NULL,
    suspect_times    jsonb       NULL,
    start_time       timestamptz NOT NULL,
    i_am_alive_time  timestamptz NOT NULL,
    etag             text        NOT NULL,
    PRIMARY KEY (cluster_id, address, port, generation)
);
