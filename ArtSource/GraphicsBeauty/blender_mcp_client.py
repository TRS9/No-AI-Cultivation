"""Use the configured Blender MCP server against the running artist session."""
import asyncio, argparse, json
from pathlib import Path
from datetime import timedelta
from mcp import ClientSession, StdioServerParameters
from mcp.client.stdio import stdio_client

async def main():
    parser=argparse.ArgumentParser();parser.add_argument('--file');parser.add_argument('--list',action='store_true');args=parser.parse_args()
    server=str(Path.home()/'.codex/tools/blender-mcp/venv/Scripts/blender-mcp.exe')
    async with stdio_client(StdioServerParameters(command=server,args=[])) as (reader,writer):
        async with ClientSession(reader,writer,read_timeout_seconds=timedelta(seconds=180)) as session:
            await session.initialize()
            if args.list:
                result=await session.list_tools()
                print(json.dumps([{'name':t.name,'inputSchema':t.inputSchema} for t in result.tools if t.name in ('execute_blender_code','get_scene_info','get_viewport_screenshot')]))
            else:
                result=await session.call_tool('execute_blender_code',{'code':Path(args.file).read_text(encoding='utf-8')})
                print(result.model_dump_json())
                if result.isError:raise RuntimeError('Blender MCP execution failed')

if __name__=='__main__':asyncio.run(main())
