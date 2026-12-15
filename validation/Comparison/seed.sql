-- Run only inside the disposable benchmark containers.
CREATE TABLE venues (id int PRIMARY KEY, label text NOT NULL);
INSERT INTO venues SELECT n, 'Venue ' || n FROM generate_series(1,100) n;
CREATE TABLE attendees (
  id int PRIMARY KEY, name text NOT NULL, venue int NOT NULL REFERENCES venues,
  checked boolean NOT NULL, token uuid NOT NULL, note text
);
INSERT INTO attendees
SELECT n, 'Attendee ' || n, (n-1)%100+1, n%2=0, md5(n::text)::uuid,
       CASE WHEN n%3=0 THEN NULL ELSE 'ticket' END
FROM generate_series(1,10000) n;
ANALYZE venues;
ANALYZE attendees;
