// sc-inflate.js - minimal streaming DEFLATE decompressor (RFC 1951).
// Fallback for DecompressionStream on old Android WebViews (< Chromium
// 114). API subset: var f = new Inflate(); f.onData = fn(Uint8Array);
// f.onError = fn(err); f.push(chunk, flushFlag). push() is resumable at
// ANY chunk boundary (including 1 byte), memory stays bounded (history
// window trimmed to 32K, consumed input dropped).
(function (global) {
  'use strict';
  var LENBASE = [3,4,5,6,7,8,9,10,11,13,15,17,19,23,27,31,35,43,51,59,67,83,99,115,131,163,195,227,258];
  var LENEXT  = [0,0,0,0,0,0,0,0,1,1,1,1,2,2,2,2,3,3,3,3,4,4,4,4,5,5,5,5,0];
  var DISTBASE= [1,2,3,4,5,7,9,13,17,25,33,49,65,97,129,193,257,385,513,769,1025,1537,2049,3073,4097,6145,8193,12289,16385,24577];
  var DISTEXT = [0,0,0,0,1,1,2,2,3,3,4,4,5,5,6,6,7,7,8,8,9,9,10,10,11,11,12,12,13,13];
  var NEEDMORE = { needMore: true };

  function makeHuff(lengths, n) {
    var maxBits = 0, i, len;
    for (i = 0; i < n; i++) if (lengths[i] > maxBits) maxBits = lengths[i];
    var codes = new Array(n).fill(0), code = 0;
    for (len = 1; len <= maxBits; len++) {
      for (i = 0; i < n; i++) if (lengths[i] === len) codes[i] = code++;
      code <<= 1;
    }
    var table = new Int32Array(1 << maxBits), k;
    for (i = 0; i < n; i++) {
      var L = lengths[i];
      if (!L) continue;
      var shift = maxBits - L, base = codes[i] << shift, fill = 1 << shift;
      var val = (L << 16) | (i + 1);
      for (k = 0; k < fill; k++) table[base + k] = val;
    }
    return { maxBits: maxBits, table: table };
  }
  function decodeSym(h, br) {
    var e = h.table[br.peek(h.maxBits)];
    if (!e) throw new Error('invalid huffman code');
    br.drop(e >> 16);
    return (e & 0xffff) - 1;
  }

  function BitReader() { this.q = new Uint8Array(0); this.pos = 0; this.bp = 0; }
  BitReader.prototype.push = function (c) {
    var rem = this.q.length - this.pos;
    var nq = new Uint8Array(rem + c.length);
    nq.set(this.q.subarray(this.pos), 0);
    nq.set(c, rem);
    this.q = nq; this.pos = 0;
  };
  BitReader.prototype.peek = function (n) { // next n bits, MSB-first, consumes nothing
    if (this.avail() < n) throw NEEDMORE;
    var v = 0, need = n, p = this.pos, bp = this.bp;
    while (need > 0) {
      var take = Math.min(need, 8 - bp);
      var part = (this.q[p] >> bp) & ((1 << take) - 1);
      var rev = 0, b;
      for (b = 0; b < take; b++) rev = (rev << 1) | ((part >> b) & 1);
      v = (v << take) | rev;
      need -= take; p++; bp = 0;
    }
    return v;
  };
  BitReader.prototype.drop = function (n) { this.bp += n; this.pos += (this.bp >> 3); this.bp &= 7; };
  BitReader.prototype.avail = function () { return (this.q.length - this.pos) * 8 - this.bp; };
  BitReader.prototype.bit = function () {
    if (this.pos >= this.q.length) throw NEEDMORE;
    var b = (this.q[this.pos] >> this.bp) & 1;
    this.bp++; if (this.bp === 8) { this.bp = 0; this.pos++; }
    return b;
  };
  BitReader.prototype.bits = function (n) { // atomic: consumes nothing if short
    if (this.avail() < n) throw NEEDMORE;
    var v = 0;
    for (var i = 0; i < n; i++) v |= this.bit() << i;
    return v;
  };
  BitReader.prototype.align = function () { if (this.bp) { this.bp = 0; this.pos++; } };
  BitReader.prototype.save = function () { return [this.pos, this.bp]; };
  BitReader.prototype.restore = function (s) { this.pos = s[0]; this.bp = s[1]; };
  BitReader.prototype.compact = function () { if (this.pos > 65536) { this.q = this.q.slice(this.pos); this.pos = 0; } };

  function Inflate() {
    this.br = new BitReader();
    this.outBuf = []; this.hist = [];
    this.state = 0; this.bfinal = 0; this.lit = null; this.dist = null;
    this.lenIdx = 0; this.len = 0; this.distSym = 0; this.lenRemain = 0; this.storedRemain = 0;
    this.onData = null; this.onError = null;
  }
  Inflate.prototype.emit = function (b) { this.outBuf.push(b); this.hist.push(b); };
  Inflate.prototype.flushOut = function () {
    if (this.outBuf.length) {
      var a = Uint8Array.from(this.outBuf); this.outBuf.length = 0;
      if (this.hist.length > 65536) this.hist = this.hist.slice(this.hist.length - 32768);
      if (this.onData) this.onData(a);
    }
  };
  Inflate.prototype.push = function (chunk, flushFlag) {
    if (this.dead) return;
    if (chunk && chunk.length) this.br.push(chunk);
    try { this.run(); }
    catch (e) {
      if (e === NEEDMORE) {
        if (flushFlag) { var t = new Error('truncated deflate stream'); if (this.onError) this.onError(t); else throw t; }
        this.flushOut(); this.br.compact();
        return;
      }
      this.dead = true;
      if (this.onError) { this.onError(e); return; }
      throw e;
    }
    this.flushOut(); this.br.compact();
    if (flushFlag && this.state !== 9) {
      var t2 = new Error('truncated deflate stream');
      if (this.onError) this.onError(t2); else throw t2;
    }
  };
  Inflate.prototype.setupDynamic = function () {
    var br = this.br;
    var hlit = br.bits(5) + 257, hdist = br.bits(5) + 1, hclen = br.bits(4) + 4;
    var order = [16,17,18,0,8,7,9,6,10,5,11,4,12,3,13,2,14,1,15];
    var clen = new Array(19).fill(0), i;
    for (i = 0; i < hclen; i++) clen[order[i]] = br.bits(3);
    var ch = makeHuff(clen, 19);
    var lengths = new Array(hlit + hdist).fill(0), idx = 0, sym;
    while (idx < hlit + hdist) {
      var save = br.save();
      try { sym = decodeSym(ch, br); }
      catch (e) { if (e === NEEDMORE) { br.restore(save); throw e; } throw e; }
      if (sym < 16) lengths[idx++] = sym;
      else if (sym === 16) {
        if (!idx) throw new Error('repeat with no previous length');
        var rep = 3 + br.bits(2), prev = lengths[idx - 1];
        for (var k = 0; k < rep; k++) lengths[idx++] = prev;
      } else if (sym === 17) { var r2 = 3 + br.bits(3); for (k = 0; k < r2; k++) lengths[idx++] = 0; }
      else { var r3 = 11 + br.bits(7); for (k = 0; k < r3; k++) lengths[idx++] = 0; }
      if (idx > hlit + hdist) throw new Error('code lengths overrun');
    }
    this.lit = makeHuff(lengths.slice(0, hlit), hlit);
    this.dist = makeHuff(lengths.slice(hlit), hdist);
  };
  Inflate.prototype.run = function () {
    var br = this.br;
    for (;;) {
      if (this.state === 0) {
        var hv = br.bits(3); // atomic: avail check inside bits() throws before consuming
        this.bfinal = hv & 1;
        var btype = (hv >> 1) & 3;
        if (btype === 0) { this.state = 5; continue; }
        if (btype === 3) throw new Error('bad block type');
        if (btype === 1) {
          var ll = new Array(288), dd = new Array(32), j;
          for (j = 0; j < 144; j++) ll[j] = 8;
          for (j = 144; j < 256; j++) ll[j] = 9;
          for (j = 256; j < 280; j++) ll[j] = 7;
          for (j = 280; j < 288; j++) ll[j] = 8;
          for (j = 0; j < 32; j++) dd[j] = 5;
          this.lit = makeHuff(ll, 288); this.dist = makeHuff(dd, 32);
          this.state = 1; continue;
        }
        this.state = 7; continue; // dynamic: header consumed, tables next
      }
      if (this.state === 7) {
        var save = br.save();
        try { this.setupDynamic(); }
        catch (e) { if (e === NEEDMORE) { br.restore(save); throw e; } throw e; }
        this.state = 1; continue;
      }
      if (this.state === 5) { // stored: header (checkpointed: align+reads atomic as a group)
        var s5 = br.save();
        var len, nlen;
        try { br.align(); len = br.bits(16); nlen = br.bits(16); }
        catch (e) { if (e === NEEDMORE) { br.restore(s5); throw e; } throw e; }
        if (len !== (~nlen & 0xffff)) throw new Error('stored length mismatch');
        this.storedRemain = len; this.state = 6; continue;
      }
      if (this.state === 6) { // stored: body, one atomic byte at a time
        while (this.storedRemain > 0) { this.emit(br.bits(8)); this.storedRemain--; }
        this.state = this.bfinal ? 9 : 0;
        if (this.state === 9) { this.flushOut(); return; }
        continue;
      }
      if (this.state === 1) {
        var s2 = br.save(), sym;
        try { sym = decodeSym(this.lit, br); }
        catch (e) { if (e === NEEDMORE) { br.restore(s2); throw e; } throw e; }
        if (sym < 256) { this.emit(sym); continue; }
        if (sym === 256) {
          if (this.bfinal) { this.state = 9; this.flushOut(); return; }
          this.state = 0; continue;
        }
        var li = sym - 257;
        if (li < 0 || li > 28) throw new Error('bad length symbol ' + sym);
        this.lenIdx = li; this.state = 2; continue;
      }
      if (this.state === 2) {
        this.len = LENBASE[this.lenIdx] + br.bits(LENEXT[this.lenIdx]);
        this.state = 3; continue;
      }
      if (this.state === 3) {
        var s3 = br.save();
        try { this.distSym = decodeSym(this.dist, br); }
        catch (e) { if (e === NEEDMORE) { br.restore(s3); throw e; } throw e; }
        if (this.distSym > 29) throw new Error('bad distance symbol');
        this.state = 4; continue;
      }
      if (this.state === 4) {
        var distVal = DISTBASE[this.distSym] + br.bits(DISTEXT[this.distSym]);
        if (distVal > this.hist.length) throw new Error('distance too far back');
        var remain = this.len;
        while (remain-- > 0) this.emit(this.hist[this.hist.length - distVal]);
        this.state = 1; continue;
      }
      return; // state 9
    }
  };
  function createInflate() { return new Inflate(); }
  var api = { Inflate: createInflate, constants: { Z_FINISH: 4 } };
  if (typeof module !== 'undefined' && module.exports) module.exports = api;
  global.SCInflate = api;
})(typeof window !== 'undefined' ? window : this);
