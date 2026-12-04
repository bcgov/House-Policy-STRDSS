# Single nginx pin for both stages below. The headers-more module must be built
# against the same nginx version as the runtime image; one ARG guarantees that.
ARG NGINX_TAG=1.30.8-alpine3.24

FROM node:26.14.0 as builder-app

ARG generate_sourcemap=false
WORKDIR /app

COPY package.json package-lock.json ./
RUN npm ci

COPY . .

RUN npm run build -- --configuration production

FROM nginx:${NGINX_TAG} as builder-modules

# NGINX_VERSION is inherited from the base image; nginx refuses to load a dynamic
# module built against any other version, so it must never be pinned separately here.
ENV MORE_HEADERS_VERSION=0.34
ENV MORE_HEADERS_GITREPO=openresty/headers-more-nginx-module

RUN wget "http://nginx.org/download/nginx-${NGINX_VERSION}.tar.gz" -O nginx.tar.gz && \
  wget "https://github.com/${MORE_HEADERS_GITREPO}/archive/v${MORE_HEADERS_VERSION}.tar.gz" -O more_headers.tar.gz

RUN apk add --no-cache --virtual .build-deps \
  gcc \
  gd-dev \
  geoip-dev \
  libc-dev \
  libxslt-dev \
  linux-headers \
  make \
  openssl-dev \
  pcre-dev \
  zlib-dev

ENV DOWNLOADS /tmp/downloads
ENV HEADERS_MORE_MODULE "${DOWNLOADS}/headers-more-nginx-module-${MORE_HEADERS_VERSION}"

RUN mkdir -p ${DOWNLOADS} && \
  CONFARGS=$(nginx -V 2>&1 | sed -n -e 's/^.*arguments: //p') \
  tar -zxC ${DOWNLOADS} -f nginx.tar.gz && \
  tar -zxC ${DOWNLOADS} -f more_headers.tar.gz && \
  cd ${DOWNLOADS}/nginx-$NGINX_VERSION && \
  ./configure --with-compat $CONFARGS --add-dynamic-module=${HEADERS_MORE_MODULE} && \
  make && make install

FROM nginx:${NGINX_TAG}

# Apply Alpine security patches for EMERALD findings (DSS-1385)
# GNU gzip provides -k. BusyBox gzip would delete the uncompressed file, which
# clients that do not send Accept-Encoding: gzip still need.
RUN apk update \
    && apk upgrade --no-cache \
    && apk add --no-cache --upgrade expat libxml2 gzip \
    && nginx -V 2>&1 | grep -q 'with-http_gzip_static_module'

ENV NGINX_DIR /usr/share/nginx

COPY --from=builder-modules /usr/local/nginx/modules/ngx_http_headers_more_filter_module.so ${NGINX_DIR}/modules/ngx_http_headers_more_filter_module.so
COPY --from=builder-app /app/dist/frontend/browser ${NGINX_DIR}/html
COPY nginx.conf nginx-security-headers.inc /etc/nginx/

COPY ./docker-entrypoint.sh /_docker-entrypoint.sh
RUN chmod +x /_docker-entrypoint.sh

# chmod after the copy. cp creates assets/ and media/ as 0755 root:root, and
# OpenShift runs as an arbitrary uid in group 0. Those directories must be
# writable or gzip cannot create .gz files next to the svg and woff2.
RUN mkdir -p /nginx/html \
    && cp -R /usr/share/nginx/html/. /nginx/html/ \
    && chgrp -R 0 /nginx \
    && chmod -R a+rwX /nginx

EXPOSE 3001
ENV TZ America/Vancouver

ENTRYPOINT ["/_docker-entrypoint.sh"]
