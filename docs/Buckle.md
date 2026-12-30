# Using Buckle

Buckle is the Belte programming language compiler.

- [Options Summary](#options-summary)
- [Running Programs](#running-programs)
- [Build Scripts](#build-scripts)
- [Building to a .NET DLL](#building-to-a-net-dll)
- [Debugging a Program](#debugging-a-program)

## Options Summary

Arguments passed that are not associated with options will be interpreted as paths. Files will be treated as source
files based on their file extension. Directories will treat all files within them (recursively) as source files based
on their file extensions.

### *-h*, *--help*

Displays a brief options summary.

### *new*

Creates a starter build script. Optionally accepts a namespace name as the next argument. Only the
[*--type*](#--typeconsolegraphics-default-console) and [*--debug*](#--debug) options can be specified in addition.

The generated build script will be placed at `Build.blt` in the working directory, and an entry point will be created
at `src/Program.blt`. Both locations must be unoccupied.

### *build*

Instead of using normal options, a build script can be used to drive the compilation. The build script is found
automatically by searching the working directory for a file named `Build.blt`. When using this option, only
[*--time*](#--time), [*--info*](#--info), [*--infoscript*](#--infoscript), [*--debug*](#--debug), and
[*--p:\<name>*](#-pname) options can be specified in addition. All other arguments must be defined in the build script
itself.

Optionally, the build script path can be specified manually by passing it's path after a `-f` or `--file` argument.

For relevant build modes, arguments can be passed with the [*--*](#---arg) option.

All other arguments not starting with `-` are passed directly to the build script.

> [Build script info](Build.md)

### *run*

Performs the same actions as [*build*](#build) but then immediately runs the output if applicable. If the build mode
does not produce a runnable output, this command fails. For build modes that execute immediately anyways
(Executing, Evaluating, etc.), this command performs identically to *build*.

Arguments can be passed with the [*--*](#---arg) option.

### *--clearcache*

Build scripts are cached to reduce compilation overhead. The cache will automatically manage its size, but it can be
completely deleted with this option (it will regenerate as needed).

### *--cacheinfo*

Displays info about the build script cache such as number of entries and the total cache size.

### *-i* (Default)

Instead of producing an executable, the program is run immediately after being compiled. This is the default behavior
when no build options are specified. There are two different methods in which the program can be run, and the compiler
gets to pick which method to use.

Currently, the compiler will always choose *--execute*.

### *-r*, *--repl*

Invokes the Repl, a Read-Eval-Print Loop where the user can enter short code snippets and get the result immediately.
The Repl is purely a command-line tool. If the *-r* or *--repl* option is passed, **all** other arguments are ignored.

For more information specifically on the Repl, see the [Repl help doc](Repl.md).

### *--type=*\[console|graphics|...] (Default *console*)

Specifies the project type.

| | |
| - | - |
| `console` (Default) | An application that interfaces purely with the console. |
| `graphics` | An application that creates a window. |
| `dll` | Builds into a dynamically linked library. |

### *--entry=\<name>*

Specifies a type name to search for the entry point (and update point) symbols in. The type can be namespace qualified
but cannot be nested.

### *--evaluate*

Instead of producing an executable, the program is run immediately after being compiled. Unlike the *-i* option, the
method of running the program is always evaluation.

The program is run in a virtual environment. The Repl uses this mode.

Note that [some features have restricted](Current/Overview.md#12-endpoint-specific-features) when using this option.

### *--execute*

Instead of producing an executable, the program is run immediately after being compiled. Unlike the *-i* option, the
method of running the program is always execution.

The program is emitted to a dynamic assembly and ran, offering better performance than *--evaluate* at the cost of
slightly longer compile time.

Note that [some features have restricted](Current/Overview.md#12-endpoint-specific-features) when using this option.

### *-t*, *--transpile*

Instead of producing an executable, the program is transpiled into C# source code after initial compilation.

This option uses the same [feature set as *--dotnet*](Current/Overview.md#12-endpoint-specific-features) with the
additional restriction of disallowing inline IL.

### *-o \<filename>*

Specifies the output file. You cannot specify this option in junction with *-i*, *--evaluate*, or *--execute*.

### *-x \[blt|belte|none] file...*, *--lang \[blt|belte|none] file...*

Specifies a language association for the following files instead of inferring association from file extension.
Currently, the only language association option is `blt` or `belte` which both mean Belte source files (this reflects
the default inferred file extensions). The option lasts for the rest of the command-line arguments or until it is
changes. Using `none` will reset to inferring file types from extensions.

### *--flat \<path>*

Specifies an input file or directory, but in the case of a directory does not search recursively for input files.

### *-- arg...*

All arguments after *--* will be passed to the program if evaluating or executing, otherwise they are ignored.

### *-m:\<count>*

Specifies the maximum number of CPU cores to use. Without this option the compilation will be concurrent and use
most cores if possible. Specifying a count of 1 will disable concurrent building.

### *-p:\<name>*

Defines a preprocessor symbol.

### *--severity=\<severity>* (Default *warning*)

The compiler stores all diagnostics of any severity. However, diagnostics are only logged or displayed if their severity
is greater than or equal to the given severity level. The default is *warning*.

| Severity | Description |
| - | - |
| *all* | Everything is shown. |
| *debug* | Verbose information is shown. Used for debugging purposes. |
| *info* | Any information hidden by default. |
| *warning* | Information that usually suggests a non-required change. |
| *error* | Any problem that prevents full compilation. |
| *fatal* | Any problem that immediately stops the compiler as it cannot continue. |

### *--warnlevel=\<warning-level>* (Default *1*)

Warnings are grouped into levels based on how "ignorable" they are. If *0* is passed as the
warning level, warnings are suppressed even if the [severity level](#--severityseverity-default-warning) indicates they
should be logged/displayed. Warnings are logged/displayed if their warning level is less than or equal to the passed
warning level. The default level is *1*.

> [List of which warnings are included on each level](WarningLevels.md)

### *--wignore=<*\[BU|RE|CL]*\<code>,...>*

Suppresses specified warnings. Warnings should be comma delimited. Warnings should be specified using their codes.

### *--winclude=<*\[BU|RE|CL]*\<code>,...>*

Specifically avoids suppressing specific warnings, even if the [severity level](#--severityseverity-default-warning) or
[warning level](#--warnlevelwarning-level-default-1) would suggest to do so. Warnings should be comma delimited.
Warnings should be specified using their codes.

### *--werror=\<warning level>*

Treats all warnings of the given warning level and lower as if they were errors (i.e. build will fail on those
warnings). If no warning level is provided, it defaults to 2.

### *--werrignore=<*\[BU|RE|CL]*\<code>,...>*

When used in junction with *--werror*, avoids promoting certain warnings to errors.

### *--werrinclude=<*\[BU|RE|CL]*\<code>,...>*

When used without *--werror*, promotes certain warnings to errors.

### *--dumpmachine*

Displays host machine information. The message will be in the form `Host: [target]`. For example, `Host: win-x64`.

### *--version*

Displays the compiler version information. The message will be in the form `Version: Buckle [version]`. The compiler
version will be in the form `MAJOR.MINOR.PATCH`.

### *--noout*

Performs a dry run of the compiler. Prevents any file IO to occur. The compiler still displays normal information.

If compiling in a mode where the program would immediately run, the program is not run.

### *--clearsubmissions*

Deletes Repl submissions. If used with *-r*, the submissions are deleted before the Repl evaluates them.

### *--nosubmissions*

Prevents loading or saving Repl submissions.

### *-d*, *--dotnet*

Compile with .NET integration. The output will be a .NET DLL that can be used in a .NET project or ran depending on the
[project type](#--typeconsolegraphics-default-console).

Note that [some features have restricted](Current/Overview.md#11-endpoint-specific-features) when using this option.

### *--modulename=\<name>*

Specifies the module name used when .NET integration is enabled. Defaults to the name of the specified output file
without the file extension, or *a* is no output file was specified. This option is purely used for debugging purposes
and should not need to be used. This option is only valid in junction with the *-d*/*--dotnet* option.

### *--ref\[,flat,copy]=\<path>*, *--reference\[,flat,copy]=\<path>*

Adds a reference when .NET integration is enabled. This reference is a path to a DLL that will be added to the program
and can then be referenced from within the program. This option is only valid in junction with the *-d*/*--dotnet*
option. If the specified path is a directory, all files ending in `.dll` inside of that directory (recursively) will be
added as references.

Optionally, `,flat` can be appended to specify that directories should not be searched recursively. `,copy` can be
appended to specify that the references libraries should be copied to the output directory.

### *--debug*

Emits a .NET PDB file containing debugging symbols. Only emits the file if the *-d*/*--dotnet* option was specified.

### *-l0*, *-l1*, *-lall*

Automatically includes certain library references. Each level includes all of the libraries from previous levels.

| l# | Libraries |
| - | - |
| `l0` | `System.Runtime.dll`, `System.IO.dll`, `System.Console.dll`, `System.Runtime.InteropServices.dll` |
| `l1` | `Diagnostics.dll`, `Compiler.dll`, `Shared.dll`, `System.Collections.dll`, `System.Collections.Immutable.dll` |
| `lall` (default) | All .NET SDK libraries |

### *--skiptm*

Specify to skip emitting template metadata when building a DLL.

Template metadata is primarily used to allow instantiating templates defined in referenced DLLs. This means that without
it, consumers of a DLL cannot instantiate templates defined within that DLL.

Note that apart from instantiation ability, template metadata also includes Belte related symbol information not tracked
by .NET. This includes [template parameter default values](Current/ClassesAndObjects.md#45-templates),
[expression constraints](Current/ClassesAndObjects.md#4511-expression-constraints), etc. This means that if a library
does not include template metadata, those features will not be available to referencing assemblies.

### *--notm*

Specify to not read template metadata from referenced DLLs. See [*--skiptm*](#--skiptm) for more information.

### *--r2r*

Specify to try to invoke Crossgen2 on the outputted assemblies.

### *--sc*

Specify to emit a synthesized code file containing result code from
[compile-time code creation](Current/Data.md#373-code-and-insert). Note that [*--verbose*](#--verbose) implies this
option.

### *--scpath=\<path>*

Specifies the directory where [*--sc*](#--sc) will dump the synthesized code file. If this is not specified but either
[*--sc*](#--sc) or [*--verbose*](#--verbose) is, then the synthesized code file will fallback to the verbose path.

### *--time*

Displays how much time each stage of compilation took.

### *--verbose*

Displays additional information about the compilation process, such as file targets, compilation time, compiler version,
etc. The user of the compiler does **not** need to know this information to properly use the compiler. This option is
typically used for debugging.

The *--noout* option overrides *--verbose*, meaning that no information will be logged if both options are used. The
*--verbose* option will automatically set the diagnostic reporting [severity level](#--severityseverity-default-warning)
to *all*, the [warning level](#--warnlevelwarning-level-default-1) to 2 (unless explicitly set higher), and will also
display [timing information](#--time).

### *--vpath=\<path>*

Specifies the path the *--verbose* mode will dump files. Defaults to the working directory.

### *--info*

Displays *--verbose* information without producing file artifacts.

### *--infoscript*

Displays minimal information to indicate when the build started and finished. This is meant for when using the compiler
as a step of a larger build process.

This option does **not** contain [*--info*](#--info)/[*--verbose*](#--verbose) information so it can be used in junction
with those.

### *--sae*

If specified, the user will be prompted for any input after argument parsing but before any compilation, and then
prompted again after compilation is finished. This allows attaching processes to the compiler before any work is done.

## Running Programs

There is no setup required. No command-line arguments are needed apart from the files to run.

Example:

*Program.blt*

```belte
Console.PrintLine("Hello, world!");
```

*Command Line*

```bash
buckle Program.blt
```

*Result (via stdout)*

```txt
Hello, world!
```

## Build Scripts

Instead of passing compilation options directly, a build script can be used. To generate a starter build script, the
[`new`](#new) command can be used. It accepts an optional project name and project type.

Some examples:

```bash
buckle new
buckle new MyProject
buckle new --type=dll
```

This command will create a `Build.blt` script in the working directory, and an entry point at `src/Program.blt`.

From there, you can use the [`build`](#build) command:

```bash
buckle build
```

This will compile the project and place it into `bin/<project name>.exe`.

To see a hello world program, run the following commands in an empty directory:

```bash
buckle new
buckle build
./bin/project.exe
```

> [Read more about customizing build scripts](Build.md)

## Building to a .NET DLL

Both the `-d` and `--type=dll` options output a .NET dll. The former outputs a dll alongside a runtime config file and
an app host executable so that the program is ready to run by using `<path/to/dll>.exe`.

The `--type=dll` option outputs a dll that can be referenced by other applications, but is not a runnable application
itself. There is no entry point.

## Debugging a Program

When [building to a .NET DLL](#building-to-a-net-dll) with the `--debug` flag, a PDB file is produced next to the output
assembly.

[Here is a sample that you can debug in VSCode](https://github.com/ryanwilsond/belte/tree/staging/samples/Debug/README.md).
