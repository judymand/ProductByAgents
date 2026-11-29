from pathlib import Path

from jinja2 import Environment, FileSystemLoader, StrictUndefined


class PromptService:
    """Loads and renders Jinja2 prompt templates from the prompts directory."""

    def __init__(self, prompts_dir: Path | None = None) -> None:
        if prompts_dir is None:
            prompts_dir = Path(__file__).resolve().parent.parent / "prompts"
        self._env = Environment(
            loader=FileSystemLoader(prompts_dir),
            autoescape=False,
            undefined=StrictUndefined,
            trim_blocks=True,
            lstrip_blocks=True,
        )

    def render(self, template_name: str, **variables: object) -> str:
        template = self._env.get_template(template_name)
        return template.render(**variables).strip()
