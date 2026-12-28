#!/usr/bin/env bash
# Builds the site and puts it and the installer on the server. Usage: ./deploy.sh root@fantoggle.com
# server/nginx.conf and server/fantoggle-counter.service are set up once by hand.
set -euo pipefail
cd "$(dirname "$0")"
host=${1:?user@host}
npx vite build --logLevel error
tar -C dist -cf - . | ssh "$host" 'rm -rf /srv/fantoggle/www.new && mkdir /srv/fantoggle/www.new && tar -C /srv/fantoggle/www.new -xf - --no-same-owner'
ssh "$host" 'cat > /srv/fantoggle/files/new.exe' < ../dist/FanToggleSetup.exe
ssh "$host" 'cd /srv/fantoggle && find www.new -type d -exec chmod 755 {} + && find www.new files -type f -exec chmod 644 {} + && mv files/new.exe files/FanToggleSetup.exe && rm -rf www.old && mv www www.old && mv www.new www && rm -rf www.old'
echo "Deployed"
