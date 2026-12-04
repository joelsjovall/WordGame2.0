-- ASP.NET Core Data Protection key ring, so auth cookies survive restarts and redeploys (operations.md §2).
CREATE TABLE data_protection_keys (
    friendly_name text PRIMARY KEY,
    xml text NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now()
);
