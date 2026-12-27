// Los modos de carrera son trozos de codigo que el juego carga del principio de MOTOGP.DAT, siempre en la misma
// direccion. Esto los separa, los envuelve en un ELF minimo, busca sus funciones y, una vez traducidos, los junta
// en una tabla para que el runtime elija el que este cargado.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

public static class Overlays
{
    const uint Base = 0x4F8000, JrRa = 0x03E00008;

    public static string Extract(string dat, int[] sizes, string dir)
    {
        var report = new StringBuilder();
        using (var f = File.OpenRead(dat))
            for (int i = 0; i < sizes.Length; i++)
            {
                var image = new byte[sizes[i]];
                for (int got = 0; got < image.Length;) got += f.Read(image, got, image.Length - got);
                int text = 0;
                for (int o = 0; o < image.Length; o += 4) if (BitConverter.ToUInt32(image, o) == JrRa) text = o + 8;
                string name = "ov" + i.ToString("00");
                File.WriteAllBytes(Path.Combine(dir, name + ".elf"), MakeElf(image, text));
                report.AppendFormat("{0}: {1:x} bytes de codigo, {2:x} en total\n", name, text, image.Length);
            }
        return report.ToString().TrimEnd();
    }

    static byte[] MakeElf(byte[] image, int text)
    {
        const int at = 0x1000;
        var names = Encoding.ASCII.GetBytes("\0.text\0.data\0.shstrtab\0");
        int strings = at + image.Length, headers = strings + 32;
        var m = new MemoryStream(); var w = new BinaryWriter(m);
        w.Write(new byte[] { 0x7F, 0x45, 0x4C, 0x46, 1, 1, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0 });
        w.Write((ushort)2); w.Write((ushort)8); w.Write(1u); w.Write(Base); w.Write(52u); w.Write((uint)headers); w.Write(0x20924001u);
        w.Write((ushort)52); w.Write((ushort)32); w.Write((ushort)1); w.Write((ushort)40); w.Write((ushort)4); w.Write((ushort)3);
        foreach (uint v in new uint[] { 1, at, Base, Base, (uint)image.Length, (uint)image.Length, 7, 0x1000 }) w.Write(v);
        w.Write(new byte[at - (int)m.Length]); w.Write(image); w.Write(names); w.Write(new byte[headers - (int)m.Length]);
        Action<uint, uint, uint, uint, uint, uint> section = (n, type, flags, addr, off, size) =>
        { foreach (uint v in new uint[] { n, type, flags, addr, off, size, 0, 0, 4, 0 }) w.Write(v); };
        section(0, 0, 0, 0, 0, 0);
        section(1, 1, 6, Base, at, (uint)text);
        section(7, 1, 3, Base + (uint)text, (uint)(at + text), (uint)(image.Length - text));
        section(13, 3, 0, 0, (uint)strings, (uint)names.Length);
        return m.ToArray();
    }

    // Completa el mapa de FunctionGaps con las llamadas y los punteros que caen dentro de una funcion
    // (casos de un switch, entradas secundarias) y da a cada funcion un nombre propio del modulo.
    public static string Finish(string elfPath, string csv, string name)
    {
        var elf = File.ReadAllBytes(elfPath);
        int sh = BitConverter.ToInt32(elf, 0x20), text = BitConverter.ToInt32(elf, sh + 40 + 20), total = BitConverter.ToInt32(elf, 52 + 16);
        Func<int, uint> word = o => BitConverter.ToUInt32(elf, 0x1000 + o);
        var ends = new SortedDictionary<uint, uint>();
        foreach (var l in File.ReadAllLines(csv).Skip(1))
        {
            var p = l.Split(',');
            ends[uint.Parse(p[1].Substring(2), NumberStyles.HexNumber)] = uint.Parse(p[2].Substring(2), NumberStyles.HexNumber);
        }
        var extra = new SortedSet<uint>();
        for (int o = 0; o + 4 <= total; o += 4)
        {
            uint v = word(o), op = v >> 26;
            if (o < text && (op == 2 || op == 3)) v = (v & 0x3FFFFFF) << 2;
            else if (o < text) continue;
            if (v >= Base && v < Base + text && (v & 3) == 0 && !ends.ContainsKey(v)) extra.Add(v);
        }
        int added = 0;
        foreach (uint v in extra)
        {
            var owner = ends.Where(e => e.Key < v && e.Value > v).Select(e => e.Value).DefaultIfEmpty(0u).Max();
            if (owner == 0) continue;
            ends[v] = owner; added++;
        }
        var lines = new List<string> { "Name,Start,End,Size" };
        lines.AddRange(ends.Select(e => string.Format("{0}_{1:x8},0x{1:X8},0x{2:X8},{3}", name, e.Key, e.Value, e.Value - e.Key)));
        File.WriteAllLines(csv, lines);
        return name + ": " + ends.Count + " funciones (" + added + " entradas secundarias)";
    }

    // Anade al mapa del ejecutable las funciones suyas a las que solo se llega desde los modulos.
    public static string AddTargets(string dir, int count, string csv, uint textStart, uint textEnd)
    {
        var ends = new SortedDictionary<uint, uint>(); var lines = File.ReadAllLines(csv).ToList();
        foreach (var l in lines.Skip(1))
        {
            var p = l.Split(','); uint s = uint.Parse(p[1].Trim('"').Substring(2), NumberStyles.HexNumber), e = uint.Parse(p[2].Trim('"').Substring(2), NumberStyles.HexNumber);
            if (!ends.ContainsKey(s) || ends[s] < e) ends[s] = e;
        }
        var wanted = new SortedSet<uint>();
        for (int i = 0; i < count; i++)
        {
            var elf = File.ReadAllBytes(Path.Combine(dir, "ov" + i.ToString("00") + ".elf"));
            int sh = BitConverter.ToInt32(elf, 0x20), text = BitConverter.ToInt32(elf, sh + 40 + 20), total = BitConverter.ToInt32(elf, 52 + 16);
            for (int o = 0; o + 4 <= total; o += 4)
            {
                uint v = BitConverter.ToUInt32(elf, 0x1000 + o), op = v >> 26;
                if (o < text && (op == 2 || op == 3)) v = (v & 0x3FFFFFF) << 2;
                else if (o < text) continue;
                if (v >= textStart && v < textEnd && (v & 3) == 0 && !ends.ContainsKey(v)) wanted.Add(v);
            }
        }
        var names = new List<string>();
        foreach (uint v in wanted)
        {
            uint owner = ends.Where(e => e.Key < v && e.Value > v).Select(e => e.Value).DefaultIfEmpty(0u).Max();
            if (owner == 0) continue;
            // "zz": al final de la lista, para no mover los demas archivos de su grupo de compilacion.
            lines.Add(string.Format("zz_{0:x8},0x{0:X8},0x{1:X8},{2}", v, owner, owner - v)); names.Add(v.ToString("x"));
        }
        File.WriteAllLines(csv, lines);
        return "funciones a las que solo llaman los modulos: " + names.Count + " " + string.Join(" ", names);
    }

    // Copia lo traducido a la carpeta comun y escribe las tablas.
    public static string Merge(string dir, int count, string output)
    {
        var declarations = new StringBuilder("#pragma once\n#include <cstdint>\nstruct R5900Context;\nclass PS2Runtime;\n");
        var tables = new StringBuilder("#include \"ps2_runtime.h\"\n#include \"runtime/ps2_overlays.h\"\n#include <ps2_overlay_functions.h>\n\nnamespace\n{\n");
        var list = new StringBuilder();
        var images = Enumerable.Range(0, count).Select(i => File.ReadAllBytes(Path.Combine(dir, "ov" + i.ToString("00") + ".elf"))).ToArray();
        int files = 0;
        for (int i = 0; i < count; i++)
        {
            string name = "ov" + i.ToString("00"), src = Path.Combine(dir, name);
            foreach (var f in Directory.GetFiles(src, name + "_*.cpp"))
            {
                File.WriteAllText(Path.Combine(output, Path.GetFileName(f)), File.ReadAllText(f)
                    .Replace("<ps2_recompiled_functions.h>", "<ps2_overlay_functions.h>").Replace("#include <ps2_recompiled_stubs.h>\n", "").Replace("#include <ps2_recompiled_stubs.h>\r\n", ""));
                files++;
            }
            foreach (var l in File.ReadAllLines(Path.Combine(src, "ps2_recompiled_functions.h"))) if (l.StartsWith("void ")) declarations.Append(l).Append('\n');

            byte[] elf = images[i];
            int sh = BitConverter.ToInt32(elf, 0x20), text = BitConverter.ToInt32(elf, sh + 40 + 20);
            ulong hash = 0xCBF29CE484222325;
            for (int o = 0; o < text; o += 4) hash = (hash ^ BitConverter.ToUInt32(elf, 0x1000 + o)) * 0x100000001B3;
            // Palabras en las que este modulo se distingue de cada uno de los demas.
            var probes = new SortedSet<int>();
            for (int k = 0; k < count; k++)
            {
                if (k == i) continue;
                Func<int, bool> differs = o => 0x1000 + o + 4 <= images[k].Length && BitConverter.ToUInt32(images[k], 0x1000 + o) != BitConverter.ToUInt32(elf, 0x1000 + o);
                if (probes.Any(differs)) continue;
                int at = 0; while (at < text && !differs(at)) at += 4;
                if (at < text) probes.Add(at);
            }
            tables.AppendFormat("    const PS2OverlayEntry k{0}Entries[] = {{\n", name);
            foreach (Match m in Regex.Matches(File.ReadAllText(Path.Combine(src, "register_functions.cpp")), @"\] = (\w+); // 0x([0-9a-f]+)"))
                tables.AppendFormat("        {{0x{0}u, {1}}},\n", m.Groups[2].Value, m.Groups[1].Value);
            tables.AppendFormat("    }};\n    const PS2OverlayProbe k{0}Probes[] = {{", name);
            foreach (int o in probes) tables.AppendFormat("{{0x{0:x}u, 0x{1:x8}u}}, ", Base + o, BitConverter.ToUInt32(elf, 0x1000 + o));
            tables.Append("};\n");
            list.AppendFormat("            registerPs2Overlay({{\"{0}\", 0x{1:x}u, 0x{2:x}u, 0x{3:x}ull, k{0}Probes, k{0}Entries}});\n", name, Base, text, hash);
        }
        tables.Append("    struct Registrar\n    {\n        Registrar()\n        {\n").Append(list).Append("        }\n    } g_registrar;\n}\n");
        File.WriteAllText(Path.Combine(output, "ov_tables.cpp"), tables.ToString());
        // La cabecera del ejecutable va precompilada: lo que anaden los modulos se declara en la suya.
        string main = Path.Combine(output, "ps2_recompiled_functions.h"), all = Path.Combine(output, "register_functions.cpp");
        var extra = Regex.Matches(File.ReadAllText(main), @"void zz_[^\n]*\n");
        foreach (Match m in extra) declarations.Append(m.Value);
        File.WriteAllText(main, Regex.Replace(File.ReadAllText(main), @"void zz_[^\n]*\n", ""));
        File.WriteAllText(all, File.ReadAllText(all).Replace("#include <ps2_recompiled_functions.h>", "#include <ps2_recompiled_functions.h>\n#include <ps2_overlay_functions.h>"));
        File.WriteAllText(Path.Combine(output, "ps2_overlay_functions.h"), declarations.ToString());
        return files + " funciones de " + count + " modulos";
    }
}