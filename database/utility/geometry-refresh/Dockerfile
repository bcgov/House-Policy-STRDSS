# Tooling image for the STR DSS jurisdiction geometry refresh.
# Provides ogr2ogr (gdal-bin) and psql (postgresql-client) so nothing needs to be installed locally.
FROM debian:trixie-slim

RUN apt-get update \
    && apt-get install -y --no-install-recommends gdal-bin postgresql-client unzip ca-certificates \
    && rm -rf /var/lib/apt/lists/*

WORKDIR /app
COPY refresh.sh patch.sh /app/
COPY sql/ /app/sql/
COPY tests/ /app/tests/
# Normalise line endings in case the files were checked out on Windows with CRLF
RUN sed -i 's/\r$//' /app/refresh.sh /app/patch.sh /app/sql/*.sql /app/tests/*.sh && chmod +x /app/refresh.sh /app/patch.sh /app/tests/*.sh

# The page's steps require the psql client encoding to match the generated SQL files (always UTF8 from ogr2ogr)
ENV PGCLIENTENCODING=UTF8 \
    DATA_DIR=/data \
    WORK_DIR=/work

ENTRYPOINT ["/app/refresh.sh"]
CMD ["--help"]
