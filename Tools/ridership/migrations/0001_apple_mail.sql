-- Sign in with Apple on Android: Apple's answer, waiting (ten minutes at most) for the phone that asked for it.
-- `state` is SHA-256 of a key only that phone holds and `nonce` the token's own nonce (SHA-256 of "nonce:" + key), so
-- only the phone that started the sign-in can pick it up. Unrelated answers under the same state never replace it.
CREATE TABLE IF NOT EXISTS apple_mail (
  state TEXT    NOT NULL,
  token TEXT    NOT NULL,
  nonce TEXT    NOT NULL,
  given TEXT    NOT NULL DEFAULT '',
  refresh TEXT  NOT NULL DEFAULT '',   -- for ending the sign-in when the player deletes their account
  at    INTEGER NOT NULL,
  PRIMARY KEY (state, token)
);
CREATE INDEX IF NOT EXISTS apple_mail_at ON apple_mail (at);
