/**
 * EJ Academy — Social Impact Card Studio (High-DPI Canvas PNG Generator)
 * Gera cards ultra-nítidos para LinkedIn (1200x630 / 1600x900) e Instagram (1080x1350)
 * 100% client-side, zero dependências externas obrigatórias.
 */
(function () {
    function hexToRgb(hex) {
        const clean = (hex || '#3b82f6').replace('#', '').trim();
        const full = clean.length === 3
            ? clean.split('').map(c => c + c).join('')
            : clean.padEnd(6, '0').slice(0, 6);
        const num = parseInt(full, 16);
        return {
            r: (num >> 16) & 255,
            g: (num >> 8) & 255,
            b: num & 255
        };
    }

    function rgba(hex, alpha) {
        const { r, g, b } = hexToRgb(hex);
        return `rgba(${r}, ${g}, ${b}, ${alpha})`;
    }

    function getBootstrapIconGlyph(iconClass) {
        const tmp = document.createElement('i');
        tmp.className = `bi ${iconClass || 'bi-award-fill'}`;
        tmp.style.position = 'fixed';
        tmp.style.left = '-9999px';
        tmp.style.top = '-9999px';
        document.body.appendChild(tmp);
        const content = window.getComputedStyle(tmp, '::before').getPropertyValue('content');
        document.body.removeChild(tmp);
        if (!content || content === 'none' || content === 'normal') return '\uF154';
        return content.replace(/^["']|["']$/g, '');
    }

    function drawRoundedRect(ctx, x, y, w, h, r) {
        const radius = Math.min(r, w / 2, h / 2);
        ctx.beginPath();
        ctx.moveTo(x + radius, y);
        ctx.arcTo(x + w, y, x + w, y + h, radius);
        ctx.arcTo(x + w, y + h, x, y + h, radius);
        ctx.arcTo(x, y + h, x, y, radius);
        ctx.arcTo(x, y, x + w, y, radius);
        ctx.closePath();
    }

    function drawHexagonPath(ctx, cx, cy, radius) {
        ctx.beginPath();
        for (let i = 0; i < 6; i++) {
            const angle = (Math.PI / 3) * i - Math.PI / 2;
            const px = cx + radius * Math.cos(angle);
            const py = cy + radius * Math.sin(angle);
            if (i === 0) ctx.moveTo(px, py);
            else ctx.lineTo(px, py);
        }
        ctx.closePath();
    }

    function wrapText(ctx, text, x, y, maxWidth, lineHeight, maxLines) {
        const words = (text || '').split(/\s+/);
        let line = '';
        let lines = [];
        for (let i = 0; i < words.length; i++) {
            const test = line ? line + ' ' + words[i] : words[i];
            if (ctx.measureText(test).width > maxWidth && line) {
                lines.push(line);
                line = words[i];
            } else {
                line = test;
            }
        }
        if (line) lines.push(line);
        if (maxLines && lines.length > maxLines) {
            lines = lines.slice(0, maxLines);
            lines[maxLines - 1] = lines[maxLines - 1].replace(/\s*\S*$/, '') + '…';
        }
        lines.forEach((l, idx) => {
            ctx.fillText(l, x, y + idx * lineHeight);
        });
        return y + lines.length * lineHeight;
    }

    function drawCyberBackground(ctx, w, h, accentHex) {
        // Fundo Midnight Deep Navy
        const bg = ctx.createLinearGradient(0, 0, w, h);
        bg.addColorStop(0, '#040814');
        bg.addColorStop(0.5, '#0a162d');
        bg.addColorStop(1, '#060c1d');
        ctx.fillStyle = bg;
        ctx.fillRect(0, 0, w, h);

        // Brilhos radiais atmosféricos
        const glow1 = ctx.createRadialGradient(w * 0.2, h * 0.25, 10, w * 0.2, h * 0.25, w * 0.52);
        glow1.addColorStop(0, rgba(accentHex, 0.28));
        glow1.addColorStop(0.55, rgba(accentHex, 0.07));
        glow1.addColorStop(1, 'rgba(0,0,0,0)');
        ctx.fillStyle = glow1;
        ctx.fillRect(0, 0, w, h);

        const glow2 = ctx.createRadialGradient(w * 0.85, h * 0.82, 10, w * 0.85, h * 0.82, w * 0.48);
        glow2.addColorStop(0, 'rgba(200, 155, 60, 0.16)');
        glow2.addColorStop(0.6, 'rgba(37, 99, 235, 0.08)');
        glow2.addColorStop(1, 'rgba(0,0,0,0)');
        ctx.fillStyle = glow2;
        ctx.fillRect(0, 0, w, h);

        // Grade sutil cyber/tech
        ctx.save();
        ctx.strokeStyle = 'rgba(148, 163, 184, 0.06)';
        ctx.lineWidth = 1;
        const step = 48;
        for (let x = 0; x <= w; x += step) {
            ctx.beginPath();
            ctx.moveTo(x, 0);
            ctx.lineTo(x, h);
            ctx.stroke();
        }
        for (let y = 0; y <= h; y += step) {
            ctx.beginPath();
            ctx.moveTo(0, y);
            ctx.lineTo(w, y);
            ctx.stroke();
        }
        ctx.restore();

        // Moldura fina metálica interna + cantoneiras douradas
        const pad = 26;
        ctx.save();
        drawRoundedRect(ctx, pad, pad, w - pad * 2, h - pad * 2, 24);
        ctx.strokeStyle = 'rgba(255, 255, 255, 0.12)';
        ctx.lineWidth = 1.5;
        ctx.stroke();

        // Cantoneiras luminosas
        const cLen = 36;
        ctx.strokeStyle = rgba(accentHex, 0.85);
        ctx.lineWidth = 3.5;
        ctx.lineCap = 'round';
        // Top-left
        ctx.beginPath();
        ctx.moveTo(pad, pad + cLen);
        ctx.lineTo(pad, pad + 18);
        ctx.quadraticCurveTo(pad, pad, pad + 18, pad);
        ctx.lineTo(pad + cLen, pad);
        ctx.stroke();
        // Bottom-right
        ctx.beginPath();
        ctx.moveTo(w - pad, h - pad - cLen);
        ctx.lineTo(w - pad, h - pad - 18);
        ctx.quadraticCurveTo(w - pad, h - pad, w - pad - 18, h - pad);
        ctx.lineTo(w - pad - cLen, h - pad);
        ctx.stroke();
        ctx.restore();
    }

    function drawEjBrandHeader(ctx, x, y, subtitle) {
        // Mini escudo EJ
        ctx.save();
        drawHexagonPath(ctx, x + 22, y + 22, 22);
        const crestGrad = ctx.createLinearGradient(x, y, x + 44, y + 44);
        crestGrad.addColorStop(0, '#0f2d5e');
        crestGrad.addColorStop(1, '#1d4ed8');
        ctx.fillStyle = crestGrad;
        ctx.fill();
        ctx.strokeStyle = '#e5b84b';
        ctx.lineWidth = 2.2;
        ctx.stroke();

        ctx.fillStyle = '#ffffff';
        ctx.font = '800 17px Cinzel, Georgia, serif';
        ctx.textAlign = 'center';
        ctx.textBaseline = 'middle';
        ctx.fillText('EJ', x + 22, y + 23);

        // Texto EJ ACADEMY
        ctx.textAlign = 'left';
        ctx.textBaseline = 'alphabetic';
        ctx.fillStyle = '#f8fafc';
        ctx.font = '800 22px Inter, sans-serif';
        ctx.fillText('EJ ACADEMY', x + 56, y + 21);

        ctx.fillStyle = '#94a3b8';
        ctx.font = '600 12px Inter, sans-serif';
        ctx.fillText(subtitle || 'CONQUISTA VERIFICADA • FORMAÇÃO TÉCNICA', x + 56, y + 39);
        ctx.restore();
    }

    function drawMetallicHexEmblem(ctx, cx, cy, radius, accentHex, iconClass, isGold) {
        ctx.save();

        // Halo neon suave atrás do hexágono
        const halo = ctx.createRadialGradient(cx, cy, radius * 0.25, cx, cy, radius * 1.65);
        halo.addColorStop(0, rgba(accentHex, 0.52));
        halo.addColorStop(0.55, rgba(accentHex, 0.14));
        halo.addColorStop(1, 'rgba(0,0,0,0)');
        ctx.fillStyle = halo;
        ctx.beginPath();
        ctx.arc(cx, cy, radius * 1.65, 0, Math.PI * 2);
        ctx.fill();

        // Anel orbital fino decorativo
        ctx.strokeStyle = rgba(accentHex, 0.28);
        ctx.lineWidth = 1.5;
        ctx.setLineDash([6, 6]);
        ctx.beginPath();
        ctx.arc(cx, cy, radius * 1.2, 0, Math.PI * 2);
        ctx.stroke();
        ctx.setLineDash([]);

        // Borda externa metálica (ouro / prata / cor)
        drawHexagonPath(ctx, cx, cy, radius);
        const rimGrad = ctx.createLinearGradient(cx - radius, cy - radius, cx + radius, cy + radius);
        if (isGold) {
            rimGrad.addColorStop(0, '#fef08a');
            rimGrad.addColorStop(0.45, '#d97706');
            rimGrad.addColorStop(1, '#78350f');
        } else {
            rimGrad.addColorStop(0, '#fde68a');
            rimGrad.addColorStop(0.45, accentHex);
            rimGrad.addColorStop(1, '#0f172a');
        }
        ctx.fillStyle = rimGrad;
        ctx.shadowColor = 'rgba(0,0,0,0.55)';
        ctx.shadowBlur = 28;
        ctx.shadowOffsetY = 12;
        ctx.fill();
        ctx.shadowBlur = 0;
        ctx.shadowOffsetY = 0;

        // Núcleo interno do emblema
        drawHexagonPath(ctx, cx, cy, radius * 0.89);
        const coreGrad = ctx.createLinearGradient(cx - radius, cy - radius, cx + radius, cy + radius);
        coreGrad.addColorStop(0, accentHex);
        coreGrad.addColorStop(0.65, '#0b1730');
        coreGrad.addColorStop(1, '#040814');
        ctx.fillStyle = coreGrad;
        ctx.fill();

        // Reflexo especular no topo do hexágono
        ctx.save();
        drawHexagonPath(ctx, cx, cy, radius * 0.89);
        ctx.clip();
        const shine = ctx.createRadialGradient(cx - radius * 0.28, cy - radius * 0.45, 5, cx, cy - radius * 0.2, radius * 0.95);
        shine.addColorStop(0, 'rgba(255, 255, 255, 0.34)');
        shine.addColorStop(0.55, 'rgba(255, 255, 255, 0.05)');
        shine.addColorStop(1, 'rgba(255, 255, 255, 0)');
        ctx.fillStyle = shine;
        ctx.fillRect(cx - radius, cy - radius, radius * 2, radius * 2);
        ctx.restore();

        // Linha fina interna
        drawHexagonPath(ctx, cx, cy, radius * 0.81);
        ctx.strokeStyle = 'rgba(255, 255, 255, 0.22)';
        ctx.lineWidth = 1.5;
        ctx.stroke();

        // Ícone Bootstrap central
        const glyph = getBootstrapIconGlyph(iconClass);
        ctx.fillStyle = '#ffffff';
        ctx.font = `${Math.round(radius * 0.82)}px "bootstrap-icons"`;
        ctx.textAlign = 'center';
        ctx.textBaseline = 'middle';
        ctx.shadowColor = 'rgba(0,0,0,0.45)';
        ctx.shadowBlur = 12;
        ctx.fillText(glyph, cx, cy + 2);

        ctx.restore();
    }

    function drawPill(ctx, x, y, text, bgColor, borderColor, textColor, fontSize) {
        ctx.save();
        ctx.font = `700 ${fontSize || 15}px Inter, sans-serif`;
        const metrics = ctx.measureText(text);
        const pw = metrics.width + 32;
        const ph = (fontSize || 15) + 18;
        drawRoundedRect(ctx, x, y, pw, ph, ph / 2);
        ctx.fillStyle = bgColor;
        ctx.fill();
        if (borderColor) {
            ctx.strokeStyle = borderColor;
            ctx.lineWidth = 1.4;
            ctx.stroke();
        }
        ctx.fillStyle = textColor;
        ctx.textAlign = 'center';
        ctx.textBaseline = 'middle';
        ctx.fillText(text, x + pw / 2, y + ph / 2 + 1);
        ctx.restore();
        return pw;
    }

    function drawQrOnCanvas(ctx, url, x, y, size) {
        ctx.save();
        drawRoundedRect(ctx, x, y, size, size, 12);
        ctx.fillStyle = '#ffffff';
        ctx.fill();
        ctx.strokeStyle = 'rgba(229, 184, 75, 0.65)';
        ctx.lineWidth = 2;
        ctx.stroke();

        if (typeof window.qrcode === 'function' && url) {
            try {
                const qr = window.qrcode(0, 'M');
                qr.addData(url);
                qr.make();
                const count = qr.getModuleCount();
                const pad = 10;
                const cell = (size - pad * 2) / count;
                ctx.fillStyle = '#0a162d';
                for (let r = 0; r < count; r++) {
                    for (let c = 0; c < count; c++) {
                        if (qr.isDark(r, c)) {
                            ctx.fillRect(x + pad + c * cell, y + pad + r * cell, Math.ceil(cell), Math.ceil(cell));
                        }
                    }
                }
            } catch (e) { }
        }
        ctx.restore();
    }

    /**
     * 1. CARD DE CONQUISTA / BADGE (Módulo, Lab VPN ou Marco)
     */
    async function renderBadgeCard(canvas, data, format) {
        await document.fonts.ready;
        const isPortrait = format === 'instagram';
        const w = isPortrait ? 1080 : 1200;
        const h = isPortrait ? 1350 : 630;
        canvas.width = w;
        canvas.height = h;
        const ctx = canvas.getContext('2d');

        const accent = data.cor || '#3b82f6';
        const isGold = data.raridade === 'Lendário';
        drawCyberBackground(ctx, w, h, accent);

        const tierLabel = data.categoria === 'Laboratorio'
            ? 'LABORATÓRIO VPN CONCLUÍDO'
            : (data.categoria === 'Curso'
                ? 'FORMAÇÃO 100% CONCLUÍDA'
                : (data.categoria === 'Marco' ? `MARCO ${String(data.raridade || 'ÉPICO').toUpperCase()}` : 'MÓDULO CONCLUÍDO'));

        if (!isPortrait) {
            // ===== LINKEDIN / X LANDSCAPE (1200 x 630) =====
            drawEjBrandHeader(ctx, 64, 56, 'BADGE OFICIAL • VERIFICADO');

            // Badge XP no canto superior direito
            const xpText = `+${data.xp || 100} XP`;
            ctx.font = '700 16px Inter, sans-serif';
            const xpW = ctx.measureText(xpText).width + 36;
            drawPill(ctx, w - 64 - xpW, 60, xpText, 'rgba(245, 158, 11, 0.16)', 'rgba(245, 158, 11, 0.55)', '#fde68a', 16);

            // Emblema gigante à esquerda
            drawMetallicHexEmblem(ctx, 250, 330, 138, accent, data.icone, isGold);

            // Conteúdo à direita
            const tx = 445;
            const maxW = 685;

            drawPill(ctx, tx, 150, tierLabel, rgba(accent, 0.18), rgba(accent, 0.55), '#f8fafc', 13);

            ctx.textAlign = 'left';
            ctx.textBaseline = 'alphabetic';
            ctx.fillStyle = '#ffffff';
            ctx.font = '800 40px Inter, sans-serif';
            const nextY = wrapText(ctx, data.titulo || 'Conquista Desbloqueada', tx, 236, maxW, 48, 2);

            ctx.fillStyle = '#cbd5e1';
            ctx.font = '400 20px Inter, sans-serif';
            wrapText(ctx, data.descricao || '', tx, nextY + 14, maxW, 30, 3);

            // Cartão de identidade do aluno
            const cardY = 448;
            drawRoundedRect(ctx, tx, cardY, maxW, 108, 16);
            ctx.fillStyle = 'rgba(255, 255, 255, 0.05)';
            ctx.fill();
            ctx.strokeStyle = 'rgba(255, 255, 255, 0.12)';
            ctx.lineWidth = 1.2;
            ctx.stroke();

            ctx.fillStyle = '#94a3b8';
            ctx.font = '600 13px Inter, sans-serif';
            ctx.fillText('CONQUISTADO POR', tx + 24, cardY + 32);

            ctx.fillStyle = '#ffffff';
            ctx.font = '700 24px Inter, sans-serif';
            ctx.fillText(data.alunoNome || 'Aluno EJ Academy', tx + 24, cardY + 64);

            ctx.fillStyle = '#fbbf24';
            ctx.font = '600 14px Inter, sans-serif';
            const metaLine = `${data.patente || 'EJ Academy'}  •  ${data.data || new Date().toLocaleDateString('pt-BR')}`;
            ctx.fillText(metaLine, tx + 24, cardY + 90);

            // Rodapé esquerdo
            ctx.fillStyle = '#64748b';
            ctx.font = '600 13px Inter, sans-serif';
            ctx.textAlign = 'center';
            ctx.fillText('academy.ejsistemaseautomacao.com.br', 250, 560);
        } else {
            // ===== INSTAGRAM FEED / STORIES (1080 x 1350) =====
            drawEjBrandHeader(ctx, 76, 72, 'BADGE OFICIAL • EJ ACADEMY');

            const xpText = `+${data.xp || 100} XP`;
            ctx.font = '700 18px Inter, sans-serif';
            const xpW = ctx.measureText(xpText).width + 38;
            drawPill(ctx, w - 76 - xpW, 76, xpText, 'rgba(245, 158, 11, 0.18)', 'rgba(245, 158, 11, 0.6)', '#fde68a', 18);

            // Emblema gigante centralizado
            drawMetallicHexEmblem(ctx, w / 2, 415, 195, accent, data.icone, isGold);

            // Pill de categoria centralizada
            ctx.font = '700 16px Inter, sans-serif';
            const pillW = ctx.measureText(tierLabel).width + 36;
            drawPill(ctx, (w - pillW) / 2, 668, tierLabel, rgba(accent, 0.2), rgba(accent, 0.65), '#ffffff', 16);

            // Título centralizado
            ctx.textAlign = 'center';
            ctx.textBaseline = 'alphabetic';
            ctx.fillStyle = '#ffffff';
            ctx.font = '800 50px Inter, sans-serif';
            const afterTitle = wrapText(ctx, data.titulo || 'Conquista Desbloqueada', w / 2, 774, w - 160, 60, 2);

            ctx.fillStyle = '#cbd5e1';
            ctx.font = '400 25px Inter, sans-serif';
            wrapText(ctx, data.descricao || '', w / 2, afterTitle + 24, w - 180, 36, 3);

            // Card do aluno na base
            const bx = 76;
            const by = 1040;
            const bw = w - 152;
            drawRoundedRect(ctx, bx, by, bw, 175, 22);
            ctx.fillStyle = 'rgba(255, 255, 255, 0.06)';
            ctx.fill();
            ctx.strokeStyle = 'rgba(255, 255, 255, 0.14)';
            ctx.lineWidth = 1.5;
            ctx.stroke();

            ctx.fillStyle = '#94a3b8';
            ctx.font = '600 16px Inter, sans-serif';
            ctx.fillText('CONQUISTADO POR', w / 2, by + 44);

            ctx.fillStyle = '#ffffff';
            ctx.font = '800 34px Inter, sans-serif';
            ctx.fillText(data.alunoNome || 'Aluno EJ Academy', w / 2, by + 94);

            ctx.fillStyle = '#fbbf24';
            ctx.font = '600 19px Inter, sans-serif';
            ctx.fillText(`${data.patente || 'EJ Academy'}  •  ${data.data || new Date().toLocaleDateString('pt-BR')}`, w / 2, by + 136);

            ctx.fillStyle = '#64748b';
            ctx.font = '600 16px Inter, sans-serif';
            ctx.fillText('academy.ejsistemaseautomacao.com.br', w / 2, 1272);
        }
    }

    /**
     * 2. CARD EXECUTIVO DE CERTIFICADO (LinkedIn 1600x900 / Instagram 1080x1350)
     */
    async function renderCertificateCard(canvas, data, format) {
        await document.fonts.ready;
        const isPortrait = format === 'instagram';
        const w = isPortrait ? 1080 : 1600;
        const h = isPortrait ? 1350 : 900;
        canvas.width = w;
        canvas.height = h;
        const ctx = canvas.getContext('2d');

        drawCyberBackground(ctx, w, h, '#c89b3c');

        // Borda interna dourada de credencial executiva
        ctx.save();
        drawRoundedRect(ctx, 42, 42, w - 84, h - 84, 20);
        ctx.strokeStyle = 'rgba(229, 184, 75, 0.45)';
        ctx.lineWidth = 2;
        ctx.stroke();
        ctx.restore();

        if (!isPortrait) {
            drawEjBrandHeader(ctx, 84, 78, 'CERTIFICADO DIGITAL VERIFICADO');

            // Selo "VERIFICADO" no topo direito
            const verLabel = 'CREDENCIAL AUTÊNTICA • SHA-256';
            ctx.font = '700 15px Inter, sans-serif';
            const vw = ctx.measureText(verLabel).width + 36;
            drawPill(ctx, w - 84 - vw, 82, verLabel, 'rgba(16, 185, 129, 0.16)', 'rgba(16, 185, 129, 0.55)', '#6ee7b7', 15);

            // Selo Dourado Executivo à direita
            drawMetallicHexEmblem(ctx, w - 260, 395, 145, '#d97706', 'bi-award-fill', true);

            // Textos principais à esquerda
            const lx = 88;
            const maxW = 1040;

            ctx.textAlign = 'left';
            ctx.textBaseline = 'alphabetic';
            ctx.fillStyle = '#e5b84b';
            ctx.font = '700 17px Cinzel, Georgia, serif';
            ctx.fillText('CERTIFICADO OFICIAL DE CONCLUSÃO', lx, 224);

            ctx.fillStyle = '#ffffff';
            ctx.font = '800 54px Inter, sans-serif';
            const yAfterCourse = wrapText(ctx, data.cursoTitulo || 'Formação Profissional', lx, 292, maxW, 64, 2);

            ctx.fillStyle = '#94a3b8';
            ctx.font = '500 22px Inter, sans-serif';
            ctx.fillText('Conferido com mérito e distinção a', lx, yAfterCourse + 22);

            ctx.fillStyle = '#fde68a';
            ctx.font = '700 44px "Playfair Display", Georgia, serif';
            ctx.fillText(data.alunoNome || 'Aluno EJ Academy', lx, yAfterCourse + 78);

            // Linha dourada
            const lineGrad = ctx.createLinearGradient(lx, 0, lx + 420, 0);
            lineGrad.addColorStop(0, '#e5b84b');
            lineGrad.addColorStop(1, 'rgba(229, 184, 75, 0)');
            ctx.fillStyle = lineGrad;
            ctx.fillRect(lx, yAfterCourse + 96, 420, 3);

            // Métricas em pills
            let px = lx;
            const py = yAfterCourse + 126;
            const pills = [
                `${data.cargaHoraria || 59} HORAS`,
                `${data.totalModulos || 35} MÓDULOS`,
                `${data.totalAulas || 454} AULAS`
            ];
            if (data.totalLabs > 0) {
                pills.push(`${data.labsConcluidos || 0}/${data.totalLabs} LABS VPN`);
            }
            pills.forEach(p => {
                const pw = drawPill(ctx, px, py, p, 'rgba(59, 130, 246, 0.16)', 'rgba(96, 165, 250, 0.45)', '#e0f2fe', 15);
                px += pw + 14;
            });

            // Rodapé com QR Code + Código + Assinatura
            const fy = h - 208;
            drawRoundedRect(ctx, lx, fy, w - lx * 2, 126, 18);
            ctx.fillStyle = 'rgba(255, 255, 255, 0.04)';
            ctx.fill();
            ctx.strokeStyle = 'rgba(255, 255, 255, 0.12)';
            ctx.lineWidth = 1.2;
            ctx.stroke();

            drawQrOnCanvas(ctx, data.urlValidacao, lx + 18, fy + 13, 100);

            ctx.fillStyle = '#94a3b8';
            ctx.font = '600 14px Inter, sans-serif';
            ctx.fillText('CÓDIGO DE AUTENTICIDADE', lx + 138, fy + 38);
            ctx.fillStyle = '#ffffff';
            ctx.font = '700 22px monospace';
            ctx.fillText(data.codigo || 'EJ-2026', lx + 138, fy + 66);

            ctx.fillStyle = '#cbd5e1';
            ctx.font = '500 14px Inter, sans-serif';
            ctx.fillText(`SHA-256: ${data.assinatura || ''}  •  Emitido em ${data.data || ''}`, lx + 138, fy + 96);

            ctx.textAlign = 'right';
            ctx.fillStyle = '#e5b84b';
            ctx.font = '700 16px Inter, sans-serif';
            ctx.fillText('Validação Pública Online', w - lx - 24, fy + 52);
            ctx.fillStyle = '#93c5fd';
            ctx.font = '600 15px Inter, sans-serif';
            ctx.fillText('academy.ejsistemaseautomacao.com.br/Certificados/Validar', w - lx - 24, fy + 82);
        } else {
            // ===== INSTAGRAM PORTRAIT (1080 x 1350) =====
            drawEjBrandHeader(ctx, 76, 76, 'CERTIFICADO DIGITAL VERIFICADO');

            drawMetallicHexEmblem(ctx, w / 2, 345, 165, '#d97706', 'bi-award-fill', true);

            ctx.textAlign = 'center';
            ctx.textBaseline = 'alphabetic';
            ctx.fillStyle = '#e5b84b';
            ctx.font = '700 19px Cinzel, Georgia, serif';
            ctx.fillText('CERTIFICADO OFICIAL DE CONCLUSÃO', w / 2, 578);

            ctx.fillStyle = '#ffffff';
            ctx.font = '800 50px Inter, sans-serif';
            const yAfterCourse = wrapText(ctx, data.cursoTitulo || 'Formação Profissional', w / 2, 646, w - 160, 58, 2);

            ctx.fillStyle = '#94a3b8';
            ctx.font = '500 22px Inter, sans-serif';
            ctx.fillText('Conferido com mérito a', w / 2, yAfterCourse + 26);

            ctx.fillStyle = '#fde68a';
            ctx.font = '700 44px "Playfair Display", Georgia, serif';
            ctx.fillText(data.alunoNome || 'Aluno EJ Academy', w / 2, yAfterCourse + 84);

            // Métricas centralizadas
            const metricsStr = `${data.cargaHoraria || 59} HORAS  •  ${data.totalModulos || 35} MÓDULOS  •  ${data.totalAulas || 454} AULAS`;
            ctx.font = '700 17px Inter, sans-serif';
            const mw = ctx.measureText(metricsStr).width + 40;
            drawPill(ctx, (w - mw) / 2, yAfterCourse + 114, metricsStr, 'rgba(59, 130, 246, 0.16)', 'rgba(96, 165, 250, 0.45)', '#e0f2fe', 17);

            // Rodapé com QR Code
            const fy = 1045;
            drawRoundedRect(ctx, 76, fy, w - 152, 180, 20);
            ctx.fillStyle = 'rgba(255, 255, 255, 0.05)';
            ctx.fill();
            ctx.strokeStyle = 'rgba(255, 255, 255, 0.14)';
            ctx.lineWidth = 1.4;
            ctx.stroke();

            drawQrOnCanvas(ctx, data.urlValidacao, 102, fy + 28, 124);

            ctx.textAlign = 'left';
            ctx.fillStyle = '#94a3b8';
            ctx.font = '600 15px Inter, sans-serif';
            ctx.fillText('CÓDIGO DE AUTENTICIDADE', 250, fy + 58);

            ctx.fillStyle = '#ffffff';
            ctx.font = '700 26px monospace';
            ctx.fillText(data.codigo || 'EJ-2026', 250, fy + 94);

            ctx.fillStyle = '#cbd5e1';
            ctx.font = '500 16px Inter, sans-serif';
            ctx.fillText(`SHA-256: ${data.assinatura || ''}`, 250, fy + 126);

            ctx.fillStyle = '#93c5fd';
            ctx.font = '600 15px Inter, sans-serif';
            ctx.fillText('academy.ejsistemaseautomacao.com.br/Certificados/Validar', 250, fy + 154);
        }
    }

    /**
     * 3. CARD DE EVOLUÇÃO / RANKING PESSOAL
     */
    async function renderProgressCard(canvas, data, format) {
        await document.fonts.ready;
        const isPortrait = format === 'instagram';
        const w = isPortrait ? 1080 : 1200;
        const h = isPortrait ? 1350 : 630;
        canvas.width = w;
        canvas.height = h;
        const ctx = canvas.getContext('2d');

        drawCyberBackground(ctx, w, h, '#3b82f6');
        drawEjBrandHeader(ctx, 64, 56, 'EVOLUÇÃO NOS ESTUDOS • EJ ACADEMY');

        const stats = [
            { label: 'PONTOS XP', val: String(data.xp || 0), color: '#fbbf24' },
            { label: 'AULAS CONCLUÍDAS', val: String(data.aulas || 0), color: '#34d399' },
            { label: 'LABS VPN', val: `${data.labs || 0}/${data.labsTotal || 35}`, color: '#38bdf8' },
            { label: 'EMBLEMAS', val: `${data.badges || 0}/${data.badgesTotal || 76}`, color: '#c084fc' }
        ];

        if (!isPortrait) {
            drawMetallicHexEmblem(ctx, 235, 345, 130, '#f59e0b', 'bi-shield-fill-check', true);

            const tx = 420;
            drawPill(ctx, tx, 130, `NÍVEL ${data.nivel || 1} • PATENTE ATUAL`, 'rgba(245, 158, 11, 0.18)', 'rgba(245, 158, 11, 0.55)', '#fde68a', 14);

            ctx.textAlign = 'left';
            ctx.fillStyle = '#ffffff';
            ctx.font = '800 40px Inter, sans-serif';
            ctx.fillText(data.alunoNome || 'Aluno EJ Academy', tx, 224);

            ctx.fillStyle = '#93c5fd';
            ctx.font = '700 24px Inter, sans-serif';
            ctx.fillText(data.patente || 'Em Evolução', tx, 266);

            // Grid 2x2 de métricas
            const gx = tx;
            const gy = 310;
            const cw = 340;
            const ch = 104;
            stats.forEach((st, idx) => {
                const col = idx % 2;
                const row = Math.floor(idx / 2);
                const x = gx + col * (cw + 20);
                const y = gy + row * (ch + 18);
                drawRoundedRect(ctx, x, y, cw, ch, 16);
                ctx.fillStyle = 'rgba(255, 255, 255, 0.05)';
                ctx.fill();
                ctx.strokeStyle = 'rgba(255, 255, 255, 0.12)';
                ctx.lineWidth = 1.2;
                ctx.stroke();

                ctx.fillStyle = '#94a3b8';
                ctx.font = '600 13px Inter, sans-serif';
                ctx.fillText(st.label, x + 22, y + 34);

                ctx.fillStyle = st.color;
                ctx.font = '800 34px Inter, sans-serif';
                ctx.fillText(st.val, x + 22, y + 80);
            });

            ctx.fillStyle = '#64748b';
            ctx.font = '600 13px Inter, sans-serif';
            ctx.textAlign = 'center';
            ctx.fillText('academy.ejsistemaseautomacao.com.br', 235, 558);
        } else {
            drawMetallicHexEmblem(ctx, w / 2, 360, 175, '#f59e0b', 'bi-shield-fill-check', true);

            const lvlText = `NÍVEL ${data.nivel || 1} • PATENTE ATUAL`;
            ctx.font = '700 16px Inter, sans-serif';
            const lw = ctx.measureText(lvlText).width + 38;
            drawPill(ctx, (w - lw) / 2, 590, lvlText, 'rgba(245, 158, 11, 0.18)', 'rgba(245, 158, 11, 0.55)', '#fde68a', 16);

            ctx.textAlign = 'center';
            ctx.fillStyle = '#ffffff';
            ctx.font = '800 48px Inter, sans-serif';
            ctx.fillText(data.alunoNome || 'Aluno EJ Academy', w / 2, 704);

            ctx.fillStyle = '#93c5fd';
            ctx.font = '700 28px Inter, sans-serif';
            ctx.fillText(data.patente || 'Em Evolução', w / 2, 756);

            const cw = 440;
            const ch = 155;
            const startX = 84;
            const startY = 825;
            stats.forEach((st, idx) => {
                const col = idx % 2;
                const row = Math.floor(idx / 2);
                const x = startX + col * (cw + 32);
                const y = startY + row * (ch + 28);
                drawRoundedRect(ctx, x, y, cw, ch, 20);
                ctx.fillStyle = 'rgba(255, 255, 255, 0.05)';
                ctx.fill();
                ctx.strokeStyle = 'rgba(255, 255, 255, 0.12)';
                ctx.lineWidth = 1.4;
                ctx.stroke();

                ctx.textAlign = 'left';
                ctx.fillStyle = '#94a3b8';
                ctx.font = '600 16px Inter, sans-serif';
                ctx.fillText(st.label, x + 28, y + 48);

                ctx.fillStyle = st.color;
                ctx.font = '800 46px Inter, sans-serif';
                ctx.fillText(st.val, x + 28, y + 114);
            });

            ctx.textAlign = 'center';
            ctx.fillStyle = '#64748b';
            ctx.font = '600 17px Inter, sans-serif';
            ctx.fillText('academy.ejsistemaseautomacao.com.br', w / 2, 1266);
        }
    }

    function downloadCanvasPng(canvas, filename) {
        const link = document.createElement('a');
        link.download = filename;
        link.href = canvas.toDataURL('image/png', 1.0);
        document.body.appendChild(link);
        link.click();
        document.body.removeChild(link);
    }

    function buildLinkedInAddCertUrl(data) {
        const params = new URLSearchParams({
            startTask: 'CERTIFICATION_NAME',
            name: data.cursoTitulo || 'Formação Profissional',
            organizationName: 'EJ Academy',
            issueYear: String(data.ano || new Date().getFullYear()),
            issueMonth: String(data.mes || (new Date().getMonth() + 1)),
            certUrl: data.urlValidacao || '',
            certId: data.codigo || ''
        });
        return `https://www.linkedin.com/profile/add?${params.toString()}`;
    }

    function buildSocialCaption(kind, data) {
        if (kind === 'certificate') {
            return `Mais uma etapa concluída com sucesso! Acabo de finalizar a formação "${data.cursoTitulo}" na EJ Academy — foram ${data.cargaHoraria || 59} horas de conteúdo intenso, ${data.totalModulos || 35} módulos, ${data.totalAulas || 454} aulas e laboratórios práticos em ambiente isolado via VPN.\n\nCredencial verificável online:\n${data.urlValidacao}\nCódigo: ${data.codigo} | Assinatura SHA-256: ${data.assinatura}\n\n#Ciberseguranca #SegurancaDaInformacao #Pentest #Tecnologia #AprendizadoContinuo #EJAcademy`;
        }
        if (kind === 'progress') {
            return `Seguindo firme na evolução técnica pela EJ Academy!\n\nStatus atual:\n• Patente: Nível ${data.nivel} — ${data.patente}\n• Experiência acumulada: ${data.xp} XP\n• Aulas concluídas: ${data.aulas}\n• Laboratórios práticos VPN: ${data.labs}/${data.labsTotal}\n• Emblemas conquistados: ${data.badges}/${data.badgesTotal}\n\nConsistência todos os dias!\n#Ciberseguranca #SegurancaDaInformacao #Pentest #HandsOn #EJAcademy`;
        }
        const tipoTexto = data.categoria === 'Laboratorio'
            ? `Acabei de validar mais um desafio prático em laboratório isolado via VPN`
            : `Acabo de conquistar uma nova competência na minha formação em Cibersegurança`;
        return `${tipoTexto} pela EJ Academy e desbloqueei o emblema "${data.titulo}" (+${data.xp || 100} XP)!\n\n${data.descricao || ''}\n\nEvoluindo na prática todos os dias.\n#Ciberseguranca #SegurancaDaInformacao #CyberSecurity #HandsOn #AprendizadoContinuo #EJAcademy`;
    }

    window.EjShareStudio = {
        renderBadgeCard,
        renderCertificateCard,
        renderProgressCard,
        downloadCanvasPng,
        buildLinkedInAddCertUrl,
        buildSocialCaption
    };
})();
