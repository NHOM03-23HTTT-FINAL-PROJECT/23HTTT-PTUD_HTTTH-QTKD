import { createServer } from 'node:net';
import { createHash } from 'node:crypto';

export function describeMail(message, index) {
  const part = message.text.split(/^--[^\n]+$/m).find(p => /^Content-Disposition:\s*attachment/im.test(p));
  let attachment = null;
  if (part) {
    const bodyAt = part.indexOf('\n\n');
    const headers = part.slice(0,bodyAt).replace(/\n[ \t]+/g,' ');
    const file = /(?:filename|name)\s*=\s*"?([^";\s]+)/i.exec(headers)?.[1] ?? null;
    const bytes = Buffer.from(part.slice(bodyAt+2).trim(), 'base64');
    attachment = { file, bytes:bytes.length, zipSignature:bytes.subarray(0,4).toString('hex'), sha256:createHash('sha256').update(bytes).digest('hex') };
  }
  return { sequence:index+1, at:message.at, to:message.to, reply:message.reply, attachment:!!attachment, document:attachment };
}

export async function startMailbox() {
  const messages = [];
  let fail = false, loseAcknowledgement = false;
  const clients = new Set();
  const server = createServer(socket => {
    clients.add(socket);
    socket.on('close',()=>clients.delete(socket));
    socket.on('error',error=>{ if (error.code !== 'ECONNRESET' && error.code !== 'EPIPE') console.error('SMTP fixture:',error.code); });
    socket.setEncoding('utf8');
    socket.write('220 sprint2.local ESMTP\r\n');
    let fragment = '', data = false, message = [], to = [];
    socket.on('data', chunk => {
      fragment += chunk;
      for (let index; (index = fragment.indexOf('\n')) >= 0;) {
        const line = fragment.slice(0,index).replace(/\r$/, '');
        fragment = fragment.slice(index+1);
        if (data && line !== '.') { message.push(line.replace(/^\.\./,'.')); continue; }
        if (data) {
          data = false;
          if (fail) socket.write('451 test delivery unavailable\r\n');
          else {
            messages.push({to:[...to],text:message.join('\n'),at:new Date().toISOString(),reply:loseAcknowledgement ? 'connection closed before 250' : '250 accepted'});
            if (loseAcknowledgement) { loseAcknowledgement=false; socket.destroy(); return; }
            socket.write('250 accepted\r\n');
          }
          to=[]; message=[]; continue;
        }
        if (/^EHLO|^HELO/i.test(line)) socket.write('250-sprint2.local\r\n250 8BITMIME\r\n');
        else if (/^RCPT TO:/i.test(line)) { to.push(line.slice(8).replace(/[<>]/g,'').trim().toLowerCase()); socket.write('250 ok\r\n'); }
        else if (/^DATA$/i.test(line)) { data=true; socket.write('354 end with dot\r\n'); }
        else if (/^QUIT$/i.test(line)) socket.end('221 bye\r\n');
        else socket.write('250 ok\r\n');
      }
    });
  });
  await new Promise((resolve,reject)=>{server.once('error',reject);server.listen(0,'127.0.0.1',resolve);});
  return {port:server.address().port,messages,loseNextReply(){loseAcknowledgement=true;},setFail(value){fail=value;},close:()=>new Promise(resolve=>{server.close(resolve);for (const client of clients) client.destroy();})};
}
