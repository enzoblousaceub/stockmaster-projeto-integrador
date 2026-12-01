/** Reduz a imagem (lado maior = maxSide) e recodifica em JPEG: menos dados enviados e menos tokens no provedor. */
export async function resizeToJpeg(file: File, maxSide = 1024, quality = 0.85): Promise<Blob> {
  const bitmap = await createImageBitmap(file, { imageOrientation: 'from-image' });
  try {
    const scale = Math.min(1, maxSide / Math.max(bitmap.width, bitmap.height));
    const w = Math.max(1, Math.round(bitmap.width * scale));
    const h = Math.max(1, Math.round(bitmap.height * scale));
    const canvas = document.createElement('canvas');
    canvas.width = w;
    canvas.height = h;
    const ctx = canvas.getContext('2d');
    if (!ctx) throw new Error('canvas indisponivel');
    ctx.fillStyle = '#fff'; // PNG/WebP com transparência
    ctx.fillRect(0, 0, w, h);
    ctx.drawImage(bitmap, 0, 0, w, h);
    return await new Promise<Blob>((resolve, reject) =>
      canvas.toBlob(b => (b ? resolve(b) : reject(new Error('falha ao comprimir'))), 'image/jpeg', quality));
  } finally {
    bitmap.close();
  }
}
